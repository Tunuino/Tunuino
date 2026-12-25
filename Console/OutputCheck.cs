using System.Buffers.Binary;
namespace Tunuino;

internal sealed partial class ProteusUsb
{
    internal record PadSnapshot(uint Millivolts,byte Flags,string[][] Rows);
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
        return new(BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(24)),b[21],rows);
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
            return DecodePads(board,map,Query(port,request,BodySize+6,800));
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
        var summary=new Label{Dock=DockStyle.Top,Height=62,Padding=new Padding(8,6,4,0)};
        var note=new Label{Dock=DockStyle.Bottom,Height=52,Padding=new Padding(8,4,4,0),ForeColor=Color.Gold,
            Text="Read only · No pulses. MCU levels do not measure connector voltage or load current.\r\n* Sampled highs only. Brief pulses can be missed. Non-input may indicate debug or another function."};
        var bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=39,Padding=new Padding(4)};
        var refresh=new Button{Text="Read now",Width=110,Height=26,FlatStyle=FlatStyle.Flat};
        var repeat=new CheckBox{Text="Refresh every second",AutoSize=true,Margin=new Padding(12,7,0,0)};
        bar.Controls.Add(refresh);bar.Controls.Add(repeat);
        dialog.Controls.Add(grid);dialog.Controls.Add(note);dialog.Controls.Add(summary);dialog.Controls.Add(bar);
        using var tick=new System.Windows.Forms.Timer{Interval=1000};
        bool loading=false,closed=false;
        ProteusUsb.Identity? last=null;
        void Clear(string reason){
            grid.Items.Clear();summary.Text=reason;
        }
        async Task Read(){
            if(closed||loading)return;
            var board=target;
            last=board;
            if(board==null||Flashing){Clear("USB offline or firmware update in progress");return;}
            if(!Version.TryParse(board.Firmware,out var version)||version<new Version(0,1,57)){
                Clear("Firmware "+board.Firmware+" · Requires Proteus 0.1.57 or later");return;
            }
            loading=true;refresh.Enabled=false;
            try{
                var x=await Task.Run(()=>Usb.ReadPads(board));
                if(closed)return;
                if(target!=board||Flashing){Clear("Connection changed");return;}
                var flags=new[]{"Trigger activity","Timer busy","Engine profile missing","Pending changes"};
                var alerts=flags.Where((_,i)=>(x.Flags&(1<<i))!=0);
                string supply=x.Millivolts==0?"unavailable / fault":(x.Millivolts/1000.0).ToString("F2")+" V";
                summary.Text=$"{DateTime.Now:HH:mm:ss}   ·   Supply {supply}   ·   Firmware {board.Firmware}\r\n"+
                    (x.Flags==0?"No firmware flags reported":string.Join(" · ",alerts));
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
            finally{loading=false;if(!closed)refresh.Enabled=true;}
        }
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
