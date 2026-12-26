using System.Buffers.Binary;
namespace Tunuino;

internal sealed partial class ProteusUsb
{
    internal record PadSnapshot(uint Millivolts,byte Flags,string[][] Rows,uint Battery,int Pg,int Owner);
    static byte[] CheckFrame(Identity board,byte[] packet,string tag){
        if(packet.Length!=BodySize+6 || BinaryPrimitives.ReadUInt16BigEndian(packet)!=BodySize)
            throw new InvalidDataException("Invalid USB length");
        var b=packet.AsSpan(2,BodySize);
        if(Crc(b)!=BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(BodySize+2)) ||
           FrameworkApi.ToHexString(b.Slice(8,12))!=board.Serial)
            throw new InvalidDataException("USB CRC or ECU identity mismatch");
        if(System.Text.Encoding.ASCII.GetString(packet,2,8)!=tag)
            throw new InvalidDataException("Read rejected · check ECU lock and firmware");
        return b.ToArray();
    }
    static PadSnapshot DecodePads(Identity board,byte[] map,byte[] observation){
        var m=CheckFrame(board,map,"TNOUTMAP");
        var b=CheckFrame(board,observation,"TNIOOBS1");
        if(m[20]!=12||m[21]!=7||b[20]!=7||b[21]>15)throw new InvalidDataException("Unexpected Proteus revision or flags");
        var rows=new string[24][];
        var pads=new HashSet<string>();
        var cavities=new HashSet<int>();
        for(int i=0;i<24;i++){
            int p=24+5*i,n=m[p],kind=m[p+1],bit=m[p+3],j=m[p+4],state=b[28+i];
            char bank=(char)m[p+2];
            string pin="P"+bank+bit;
            if(n!=1+i/2||kind!=i%2||"BCDG".IndexOf(bank)<0||bit>15||j<1||j>35||
               !pads.Add(pin)||!cavities.Add(j)||state>7)
                throw new InvalidDataException("Invalid channel mapping or pad status");
            rows[i]=new[]{(kind==0?"LS":"IGN")+n,pin,j.ToString(),(state&1)!=0?"HIGH":"LOW",
                (state&2)!=0?"Yes":"No",(state&4)!=0?"Non-input":"Input"};
        }
        uint gated=BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(24));
        if(!b.AsSpan(52,4).SequenceEqual("PG01"u8)){
            if(Version.TryParse(board.Firmware,out var v)&&v>=new Version(0,1,62))
                throw new InvalidDataException("Missing sensor supply status");
            return new(gated,b[21],rows,gated,gated==0?-1:0,0);
        }
        uint battery=BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(56));
        if(b[60]>4||b[61]>3||gated!=(b[60]==0?battery:0))
            throw new InvalidDataException("Invalid sensor supply status");
        return new(gated,b[21],rows,battery,b[60],b[61]);
    }
    internal PadSnapshot ReadPads(Identity board){
        lock(gate){
            if(paused||port==null||!port.IsOpen)throw new IOException("USB offline");
            var request=new byte[BodySize];
            FrameworkApi.FromHexString(board.Serial).CopyTo(request,8);
            "TNOUTGET"u8.CopyTo(request);
            request[20]=12;
            var map=Query(port,request,BodySize+6,800);
            "TNIOCHK1"u8.CopyTo(request);
            request[20]=0;
            var pads=DecodePads(board,map,Query(port,request,BodySize+6,800));
            if(pads.Pg>=0)return pads;
            // Legacy firmware reports zero interlocked voltage on PG failure.
            // Read the calibration snapshot for display only.
            byte[] Page(string tag){
                var cmd=System.Text.Encoding.ASCII.GetBytes(tag);
                var packet=Query(port,cmd,38,800);
                if(packet.Length!=38||!packet.SequenceEqual(Frame(packet.AsSpan(2,32).ToArray()))||
                   !packet.AsSpan(2,8).SequenceEqual(cmd))
                    throw new InvalidDataException("Invalid sensor snapshot");
                return packet;
            }
            var first=Page("TNCAL000");
            var volts=Page("TNCAL003");
            var rails=Page("TNCAL004");
            if(!first.AsSpan(10,8).SequenceEqual(volts.AsSpan(10,8))||
               !first.AsSpan(10,8).SequenceEqual(rails.AsSpan(10,8)))
                throw new InvalidDataException("Sensor snapshot expired, read again");
            uint pg=BinaryPrimitives.ReadUInt32BigEndian(rails.AsSpan(30));
            uint valid=BinaryPrimitives.ReadUInt32BigEndian(first.AsSpan(14));
            return pads with {Battery=(valid&32768)!=0?BinaryPrimitives.ReadUInt32BigEndian(volts.AsSpan(30)):0,
                              Pg=pg<=4?(int)pg:4};
        }
    }
    internal static bool FixtureAllowed(PadSnapshot x,int k)=>x.Pg==0&&x.Owner==0&&k>=0&&k<24&&x.Millivolts>=11000&&x.Millivolts<=14500&&
        (x.Flags&11)==0&&x.Rows[k][3]=="LOW"&&x.Rows[k][4]=="No"&&x.Rows[k][5]=="Input";
    internal void FixtureOnce(Identity board,int k,string[] selected,System.Threading.CancellationToken stop=default){
        lock(gate){
            if(paused||port==null||!port.IsOpen)throw new IOException("USB offline");
            stop.ThrowIfCancellationRequested();
            var x=ReadPads(board);
            if(!FixtureAllowed(x,k)||!x.Rows[k].SequenceEqual(selected))
                throw new InvalidDataException("Channel or conditions changed");
            var req=new byte[BodySize];
            FrameworkApi.FromHexString(board.Serial).CopyTo(req,8);
            "TNFXARM1"u8.CopyTo(req);
            req[20]=(byte)k;req[21]=byte.Parse(selected[2]);
            "NOLOAD07"u8.CopyTo(req.AsSpan(22));
            stop.ThrowIfCancellationRequested();
            var ack=CheckFrame(board,Query(port,req,BodySize+6,800),"TNFXACK1");
            if(!ack.AsSpan(20,10).SequenceEqual(req.AsSpan(20,10)))throw new InvalidDataException("Wrong fixture channel");
            ack.AsSpan(30,16).CopyTo(req.AsSpan(30));
            "TNFXONE1"u8.CopyTo(req);
            stop.ThrowIfCancellationRequested();
            var done=CheckFrame(board,Query(port,req,BodySize+6,800),"TNFXEND1");
            if(!done.AsSpan(20,26).SequenceEqual(req.AsSpan(20,26)))throw new InvalidDataException("Unconfirmed pulse");
        }
    }
    internal byte[] FixtureSequence(Identity board,int[] order,PadSnapshot snapshot,CancellationToken cancel){
        lock(gate){
            if(paused||port==null||!port.IsOpen)throw new IOException("USB offline");
            byte[] p=new byte[BodySize];
            "TNFXSEQ1"u8.CopyTo(p);FrameworkApi.FromHexString(board.Serial).CopyTo(p,8);
            "NOLOAD07"u8.CopyTo(p.AsSpan(20));p[28]=checked((byte)order.Length);
            for(int i=0;i<order.Length;i++){
                p[29+2*i]=(byte)order[i];p[30+2*i]=byte.Parse(snapshot.Rows[order[i]][2]);
            }
            cancel.ThrowIfCancellationRequested();
            var ack=CheckFrame(board,Query(port,p,BodySize+6,800),"TNFXRDY1");
            if(ack[77]!=order[0]||!ack.AsSpan(20,57).SequenceEqual(p.AsSpan(20,57)))throw new InvalidDataException("Sequence rejected");
            return ack;
        }
    }
    internal byte[] FixtureNext(Identity board,int k,byte[] ack,CancellationToken cancel){
        lock(gate){
            if(paused||port==null||!port.IsOpen||ack[77]!=k)throw new IOException("USB or output order changed");
            var p=new byte[BodySize];
            "TNFXNXT1"u8.CopyTo(p);ack.AsSpan(8,20).CopyTo(p.AsSpan(8));
            p[28]=(byte)k;ack.AsSpan(80,16).CopyTo(p.AsSpan(80));
            cancel.ThrowIfCancellationRequested();
            var done=CheckFrame(board,Query(port,p,BodySize+6,800),"TNFXRUN1");
            if(done[28]!=k)throw new InvalidDataException("Unconfirmed physical channel");
            return done;
        }
    }
    internal void FixtureEnd(Identity board){
        lock(gate){
            if(paused||port==null||!port.IsOpen)return;
            var p=new byte[BodySize];
            "TNFXOFF1"u8.CopyTo(p);FrameworkApi.FromHexString(board.Serial).CopyTo(p,8);
            CheckFrame(board,Query(port,p,BodySize+6,800),"TNFXOFF1");
        }
    }
    internal static void VerifyPadRead(){
        var board=new Identity("0.1.57",new string('0',24));
        var m=new byte[BodySize];var b=new byte[BodySize];
        "TNOUTMAP"u8.CopyTo(m);"TNIOOBS1"u8.CopyTo(b);
        m[20]=12;m[21]=b[20]=7;b[21]=15;b[28]=7;
        BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(24),12500);
        for(int i=0;i<24;i++){
            int p=24+5*i;
            m[p]=(byte)(1+i/2);m[p+1]=(byte)(i%2);m[p+2]=(byte)(i<16?'B':'C');
            m[p+3]=(byte)(i%16);m[p+4]=(byte)(1+i);
        }
        var x=DecodePads(board,Frame(m),Frame(b));
        if(x.Millivolts!=12500||x.Flags!=15||x.Rows[23][0]!="IGN12"||
           string.Join("/",x.Rows[0])!="LS1/PB0/1/HIGH/Yes/Non-input")throw new InvalidOperationException("Pad report");
        if(FixtureAllowed(x,0)||FixtureAllowed(x,1))throw new InvalidOperationException("Unsafe fixture flags");
        b[21]=0;
        var clean=DecodePads(board,Frame(m),Frame(b));
        if(FixtureAllowed(clean,0)||!FixtureAllowed(clean,1)||FixtureAllowed(clean,24)||
           FixtureAllowed(clean with {Millivolts=0},1))throw new InvalidOperationException("Fixture gating");
        var fault=(byte[])b.Clone();
        "PG01"u8.CopyTo(fault.AsSpan(52));
        BinaryPrimitives.WriteUInt32BigEndian(fault.AsSpan(56),13276);
        BinaryPrimitives.WriteUInt32BigEndian(fault.AsSpan(24),0);
        fault[60]=3;
        var blocked=DecodePads(board,Frame(m),Frame(fault));
        if(blocked.Battery!=13276||blocked.Pg!=3||FixtureAllowed(blocked,1)||
           FixtureAllowed(clean with {Owner=1},1))throw new InvalidOperationException("PG gating");
        void Reject(byte[] packet){
            try{DecodePads(board,Frame(m),packet);}
            catch(InvalidDataException){return;}
            throw new InvalidOperationException("Invalid observation accepted");
        }
        var bad=Frame(b);bad[30]^=1;Reject(bad);
        b[8]=1;Reject(Frame(b));b[8]=0;
        b[28]=8;Reject(Frame(b));b[28]=0;
        m[33]=m[28];Reject(Frame(b));
    }
}

internal sealed partial class StartWindow
{
    void ShowOutputCheck(){
        using var dialog=new Form{Text="Proteus v0.7 · Output check",StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(650,590),MinimumSize=new Size(530,380),BackColor=Color.FromArgb(31,31,34),ForeColor=Color.White,ShowInTaskbar=false};
        var grid=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,MultiSelect=false,
            BackColor=Color.FromArgb(45,45,48),ForeColor=Color.White,BorderStyle=BorderStyle.None,HeaderStyle=ColumnHeaderStyle.Nonclickable};
        foreach(var title in new[]{"Output","MCU","J102","Level","High since reset*","GPIO mode"})
            grid.Columns.Add(title,Math.Max(85,TextRenderer.MeasureText(title,grid.Font).Width+30));
        var summary=new Label{Dock=DockStyle.Top,Height=78,Padding=new Padding(8,6,4,0)};
        var note=new Label{Dock=DockStyle.Bottom,Height=52,Padding=new Padding(8,4,4,0),ForeColor=Color.Gold,
            Text="Read now is passive. Physical pulse drives one pin. Disconnect ALL loads and vehicle wiring.\r\n* Sampled highs only. Brief pulses can be missed. Non-input may indicate debug or another function."};
        var bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=39,Padding=new Padding(4)};
        var refresh=new Button{Text="Read now",Width=110,Height=26,FlatStyle=FlatStyle.Flat};
        var repeat=new CheckBox{Text="Refresh every second",AutoSize=true,Margin=new Padding(12,7,0,0)};
        bar.Controls.Add(refresh);bar.Controls.Add(repeat);
        var pulse=new Button{Text="Physical pulse · 100 µs",Width=190,Height=27,FlatStyle=FlatStyle.Flat,ForeColor=Color.Orange,Enabled=false};
        bar.Controls.Add(pulse);
        bar.Height=70;
        var outcome=new Label{Dock=DockStyle.Bottom,Height=45,Padding=new Padding(8,3,4,0),Text="Select one physical output · Requires firmware 0.1.58+ and an isolated, unloaded bench."};
        dialog.Controls.Add(grid);dialog.Controls.Add(outcome);dialog.Controls.Add(note);dialog.Controls.Add(summary);dialog.Controls.Add(bar);
        using var tick=new System.Windows.Forms.Timer{Interval=1000};
        bool loading=false,closed=false;
        ProteusUsb.Identity? last=null;
        ProteusUsb.PadSnapshot? reading=null;
        bool firing=false;
        int Selected()=>grid.SelectedIndices.Count==1?grid.SelectedIndices[0]:-1;
        void EnablePulse(){
            pulse.Enabled=!loading&&!firing&&!Flashing&&last!=null&&target==last&&
                Version.TryParse(last.Firmware,out var version)&&version>=new Version(0,1,58)&&
                reading!=null&&ProteusUsb.FixtureAllowed(reading,Selected());
        }
        grid.SelectedIndexChanged+=(_,_)=>EnablePulse();
        void Clear(string reason){
            reading=null;pulse.Enabled=false;
            grid.Items.Clear();summary.Text=reason;
        }
        async Task Read(){
            if(closed||loading||firing)return;
            var board=target;
            last=board;
            if(board==null||Flashing){Clear("USB offline or firmware update in progress");return;}
            if(!Version.TryParse(board.Firmware,out var version)||version<new Version(0,1,57)){
                Clear("Firmware "+board.Firmware+" · Requires Proteus 0.1.57 or later");return;
            }
            loading=true;refresh.Enabled=false;pulse.Enabled=false;
            try{
                var x=await Task.Run(()=>Usb.ReadPads(board));
                if(closed)return;
                if(target!=board||Flashing){Clear("Connection changed");return;}
                var flags=new[]{"Trigger activity","Timer busy","Engine profile missing","Pending changes"};
                var alerts=flags.Where((_,i)=>(x.Flags&(1<<i))!=0);
                string supply=x.Battery==0?"unavailable":(x.Battery/1000.0).ToString("F3")+" V";
                string Pg(int bit)=>x.Owner!=0||x.Pg<0||x.Pg==4?"unknown":(x.Pg&bit)!=0?"LOW (fault)":"HIGH";
                string owner=((x.Owner&1)!=0?" · LSE active":"")+((x.Owner&2)!=0?" · PC14/15 conflict":"");
                string ls8=x.Rows[14][5]=="Input"?"":" · LS8 "+x.Rows[14][1]+" non-input";
                summary.Text=$"{DateTime.Now:HH:mm:ss}   ·   VBAT {supply}   ·   Firmware {board.Firmware}\r\n"+
                    $"PG1 {Pg(1)}   ·   PG2 {Pg(2)}{owner}{ls8}\r\n"+
                    (x.Millivolts==0||x.Owner!=0?"Test inhibited · ":"")+string.Join(" · ",alerts);
                reading=x;
                grid.BeginUpdate();
                try{
                    for(int i=0;i<x.Rows.Length;i++){
                        var row=x.Rows[i];
                        if(grid.Items.Count<=i)grid.Items.Add(new ListViewItem(row));
                        var item=grid.Items[i];
                        for(int j=0;j<row.Length;j++)item.SubItems[j].Text=row[j];
                        item.ForeColor=row[3]=="HIGH"||row[5]=="Non-input"?Color.Orange:row[4]=="Yes"?Color.Khaki:Color.White;
                    }
                }finally{grid.EndUpdate();}
            }catch(Exception e){if(!closed){Clear(e.Message);repeat.Checked=false;}}
            finally{loading=false;if(!closed){refresh.Enabled=true;EnablePulse();}}
        }
        dialog.FormClosing+=(_,e)=>{if(firing&&e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
        pulse.Click+=async (_,_)=>{
            int k=Selected();
            var board=last;
            if(!pulse.Enabled||firing||loading||board==null||reading==null||k<0)return;
            var row=reading.Rows[k];
            firing=true;repeat.Checked=false;repeat.Enabled=refresh.Enabled=pulse.Enabled=grid.Enabled=false;
            try{
                string description=$"{row[0]} · {row[1]} · J102/{row[2]}";
                if(MessageBox.Show(dialog,$"REAL pulse on {description} (100 µs).\r\nPhysical pin, independent of firing order and Output Config.\r\n\r\nConfirm the ECU is on an isolated bench with ALL loads and vehicle wiring disconnected, including injectors, coils, ignition modules and fuel pump. Only measurement equipment may be connected to the output.\r\n\r\nIssue one pulse?",
                    "Unloaded Proteus only",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                if(closed||Flashing||target!=board||last!=board||reading==null)return;
                outcome.Text="Waiting for MCU confirmation · "+description;
                await Task.Run(()=>Usb.FixtureOnce(board,k,row));
                if(!closed)outcome.Text="MCU pulse acknowledged · "+description+" · Verify J102 independently. Read again before another pulse.";
            }catch(Exception e){
                if(!closed)outcome.Text="Unconfirmed · A pulse may have occurred. No retry. "+e.Message;
            }finally{
                firing=false;
                if(!closed){Clear("Read again to check the MCU pins and supply.");repeat.Enabled=refresh.Enabled=grid.Enabled=true;}
            }
        };
        refresh.Click+=async (_,_)=>await Read();
        tick.Tick+=async (_,_)=>{
            if(target!=last||Flashing){Clear("Connection changed · Read again");last=target;repeat.Checked=false;}
            else if(repeat.Checked)await Read();
        };
        dialog.Shown+=async (_,_)=>{tick.Start();await Read();};
        dialog.FormClosed+=(_,_)=>{closed=true;tick.Stop();};
        dialog.ShowDialog(this);
    }
}
