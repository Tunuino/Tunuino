using System.Buffers.Binary;
using System.Globalization;
namespace Tunuino;

internal sealed partial class ProteusUsb
{
    internal record SensorRecord(uint Revision,byte[] Data,uint Flags,uint Pa,uint Milli);
    internal static SensorRecord DecodeSensors(Identity board,byte[] reply){
        if(reply.Length!=BodySize+6||BinaryPrimitives.ReadUInt16BigEndian(reply)!=BodySize)
            throw new InvalidDataException("WB01 frame");
        var body=reply.AsSpan(2,BodySize);
        if(!body.StartsWith("TNWBLIN1"u8)||FrameworkApi.ToHexString(body.Slice(8,12))!=board.Serial||
           Crc(body)!=BinaryPrimitives.ReadUInt32BigEndian(reply.AsSpan(BodySize+2)))
            throw new InvalidDataException("WB01 · UID / CRC / ECU state");
        uint Word(int offset)=>BinaryPrimitives.ReadUInt32BigEndian(reply.AsSpan(2+offset));
        return new(BinaryPrimitives.ReadUInt32LittleEndian(body[20..]),body.Slice(24,256).ToArray(),Word(284),Word(288),Word(292));
    }
    internal SensorRecord Sensors(Identity board,SensorRecord? edit=null){
        lock(gate){
            if(Poll().Board!=board||port==null||!Version.TryParse(board.Firmware,out var version)||version<new Version(0,1,50))
                throw new IOException("Proteus v0.7 · USB 0.1.50+");
            byte[] request=new byte[BodySize];
            "TNWBGET1"u8.CopyTo(request);
            FrameworkApi.FromHexString(board.Serial).CopyTo(request,8);
            var prior=DecodeSensors(board,Query(port,request,BodySize+6,6000));
            if(edit==null)return prior;
            if(edit.Data.Length!=256||edit.Revision!=prior.Revision)throw new IOException("WB01 · Read ECU");
            byte[] put=(byte[])request.Clone();
            "TNWBPUT1"u8.CopyTo(put);
            BinaryPrimitives.WriteUInt32LittleEndian(put.AsSpan(20),prior.Revision);
            edit.Data.CopyTo(put,24);
            var ack=DecodeSensors(board,Query(port,put,BodySize+6,8000));
            var check=DecodeSensors(board,Query(port,request,BodySize+6,6000));
            if(ack.Revision!=check.Revision||!edit.Data.SequenceEqual(ack.Data)||!edit.Data.SequenceEqual(check.Data))
                throw new IOException("WB01 · Flash readback");
            return check;
        }
    }
}

internal sealed partial class StartWindow
{
    private static byte[] SensorProfile(int map,int lambda,int rail,decimal[][] curves){
        if(map is <0 or >10||lambda is <0 or >10||map==lambda||rail is <0 or >2)
            throw new InvalidDataException("MAP AV1–11 ≠ λ AV1–11 · MAP supply 0/1/2");
        byte[] bytes=new byte[256];
        "WB01"u8.CopyTo(bytes);
        bytes[4]=(byte)map;bytes[5]=(byte)lambda;bytes[6]=(byte)rail;
        void Set(int pos,uint n)=>BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(pos),n);
        for(int k=0;k<2;k++){
            var a=curves[k];
            string unit=k==0?"MAP (0.001–2000 kPa)":"λ (0.100–5.000)";
            if(a.Length is <4 or >30||a.Length%2!=0)throw new InvalidDataException(unit+" · 2–15 points");
            int offset=8+124*k;
            Set(offset,(uint)a.Length/2);
            for(int j=0;j<a.Length;j+=2){
                decimal x=a[j],y=a[j+1];
                if(x<0||x>5000||x!=decimal.Truncate(x)||y<(k==0?.001m:.1m)||y>(k==0?2000:5)||y!=decimal.Round(y,3)||
                   j>0&&(x<=a[j-2]||y==a[j-1]||(y>a[j-1])!=(a[3]>a[1])))
                    throw new InvalidDataException(unit+" · #"+(j/2+1)+" · 0–5000 mV ↑ · 0.001 ↑/↓");
                Set(offset+4+j*4,(uint)x);
                Set(offset+8+j*4,(uint)(y*1000));
            }
        }
        return bytes;
    }
    private static decimal[][] SensorCurves(byte[] bytes){
        uint Get(int p)=>BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(p));
        decimal[][] curves=new decimal[2][];
        for(int k=0;k<2;k++){
            int p=8+124*k;
            uint n=Get(p);
            if(n is <2 or >15)throw new InvalidDataException("WB01 points");
            curves[k]=Enumerable.Range(0,(int)n*2).Select(i=>Get(p+4+i*4)/(i%2==0?1m:1000m)).ToArray();
        }
        if(!SensorProfile(bytes[4],bytes[5],bytes[6],curves).SequenceEqual(bytes))throw new InvalidDataException("WB01");
        return curves;
    }
    private byte[]? sensorDraft;
    private void SensorDialog(bool pt){
        string T(string en,string local)=>pt?local:en;
        using var form=new Form{Text="Proteus v0.7 · MAP + Wideband · WB01",StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(650,560),BackColor=Color.FromArgb(32,32,35),ForeColor=Color.White,Font=Font,AutoScroll=true,MaximizeBox=false};
        void Add(Control c,int x,int y,int w,int h){
            c.SetBounds(x,y,w,h);form.Controls.Add(c);
        }
        void LabelAt(string s,int x,int w)=>Add(new Label{Text=s},x,12,w,22);
        LabelAt("MAP · "+T("absolute","absoluto"),15,180);
        LabelAt("λ · "+T("external controller","controlador externo"),220,190);
        LabelAt(T("MAP supply","Alimentação MAP"),425,205);
        ComboBox Pick(int x,string[] items){
            var box=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
            box.Items.AddRange(items);Add(box,x,35,195,26);return box;
        }
        var channels=Enumerable.Range(1,11).Select(i=>"AV"+i).ToArray();
        var map=Pick(15,channels);var lambda=Pick(220,channels);
        var rail=Pick(425,["0 · "+T("Independent","Independente"),"1 · 5 V","2 · 5 V"]);
        DataGridView Grid(int x,string output){
            var grid=new DataGridView{AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,
                RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,ForeColor=Color.Black,
                BackgroundColor=Color.FromArgb(64,65,66),ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize};
            grid.Columns.Add("mv","mV");grid.Columns.Add("out",output);
            foreach(DataGridViewColumn col in grid.Columns)col.SortMode=DataGridViewColumnSortMode.NotSortable;
            grid.DefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleCenter;
            grid.Rows.Add(15);Add(grid,x,74,302,355);return grid;
        }
        var grids=new[]{Grid(15,"MAP (kPa)"),Grid(330,"Lambda (λ)")};
        Add(new Label{Text=T("2–15 pairs per sensor · Increasing mV · Read ECU before saving both curves.","2–15 pares por sensor · mV crescentes · Lê a ECU antes de gravar ambas as curvas.")},15,438,620,25);
        var status=new Label{ForeColor=Color.Gold,Text="USB · Firmware 0.1.50+"};
        Add(status,15,466,620,38);
        Button ActionButton(string title,int x){
            var b=new Button{Text=title,FlatStyle=FlatStyle.Flat};Add(b,x,510,195,32);return b;
        }
        var local=ActionButton(T("Keep in session","Manter na sessão"),15);
        var read=ActionButton(T("Read ECU","Ler ECU"),220);
        var write=ActionButton(T("Save to ECU","Gravar na ECU"),425);
        write.Enabled=false;
        void LoadData(byte[] data){
            var values=SensorCurves(data);
            map.SelectedIndex=data[4];lambda.SelectedIndex=data[5];rail.SelectedIndex=data[6];
            for(int k=0;k<2;k++)for(int i=0;i<30;i++)
                grids[k][i%2,i/2].Value=i<values[k].Length?values[k][i].ToString("0.###"):null;
        }
        var sync=syncMaps[4];
        bool automatic=syncBoard!=null&&Version.Parse(syncBoard.Firmware)>=new Version(0,1,55);
        var initial=automatic?(sync.Pending??sync.Baseline):null;
        if(initial!=null&&initial[0]!=0)LoadData(initial.Take(256).ToArray());
        else if(sensorDraft!=null)LoadData(sensorDraft);
        decimal[] Points(DataGridView grid){
            grid.EndEdit();
            var points=new List<decimal>();
            foreach(DataGridViewRow row in grid.Rows){
                var pair=row.Cells.Cast<DataGridViewCell>().Select(c=>Convert.ToString(c.Value)?.Trim()??"").ToArray();
                if(pair.All(s=>s==""))continue;
                foreach(string s in pair){
                    if(!decimal.TryParse(s.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var number))
                        throw new InvalidDataException(grid.Columns[1].HeaderText+" · #"+(row.Index+1));
                    points.Add(number);
                }
            }
            return points.ToArray();
        }
        byte[] Collect()=>SensorProfile(map.SelectedIndex,lambda.SelectedIndex,rail.SelectedIndex,grids.Select(Points).ToArray());
        local.Click+=(_,_)=>{try{sensorDraft=Collect();form.Close();}catch(Exception ex){status.Text=ex.Message;}};
        ProteusUsb.Identity? source=null;
        ProteusUsb.SensorRecord? last=null;
        bool busy=false;
        form.FormClosing+=(_,e)=>{if(busy)e.Cancel=true;};
        async Task Transfer(bool save){
            var board=target;
            if(busy||board==null||Flashing){status.Text="USB · Proteus v0.7 · 0.1.50+";return;}
            try{
                if(save&&(last==null||source!=board))throw new IOException(T("Read ECU first","Lê primeiro a ECU"));
                byte[]? data=save?Collect():null;
                var question=save?T("Replace both curves in flash? Engine stopped.","Substituir as duas curvas na memória permanente? Motor parado."):
                    T("Load stored curves over local edits?","Substituir as edições locais pelas curvas gravadas?");
                if(MessageBox.Show(form,board.Serial+"\n"+question,form.Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                busy=true;form.Enabled=false;status.Text="USB…";
                var result=await Task.Run(()=>Usb.Sensors(board,save?last! with{Data=data!}:null));
                if(target!=board||Flashing)throw new IOException("USB");
                bool empty=result.Data.All(b=>b==0);
                if(!empty){LoadData(result.Data);sensorDraft=result.Data;}
                if(automatic&&!empty){
                    sync.Baseline=new byte[2031];result.Data.CopyTo(sync.Baseline,0);
                    sync.Conflict=false;
                }
                source=board;last=result;
                string m=(result.Flags&5)==0?$"{result.Pa/1000m:0.000} kPa":"—";
                string l=(result.Flags&6)==0?$"{result.Milli/1000m:0.000}":"—";
                status.Text=(empty?T("ECU unconfigured","ECU por configurar"):save?T("Saved and verified","Gravado e verificado"):T("Read","Lido"))+
                    $" · rev {result.Revision} · MAP {m} · λ {l}";
            }catch(Exception ex){last=null;status.Text=T("Not confirmed","Sem confirmação")+" · "+ex.Message;}
            finally{busy=false;form.Enabled=true;write.Enabled=last!=null;}
        }
        read.Click+=async(_,_)=>await Transfer(false);
        write.Click+=async(_,_)=>await Transfer(true);
        if(automatic){
            var originalBoard=syncBoard;
            bool follow=initial!=null&&initial[0]!=0;
            void Notify(){
                if(form.IsDisposed)return;
                if(syncBoard!=originalBoard||sync.Conflict){follow=false;status.Text="USB · Sync paused";return;}
                read.Enabled=write.Enabled=!sync.Busy&&sync.Pending==null;
                if(!follow)return;
                status.Text=sync.Pending==null?"ECU · Flash verified · Auto sync":sync.Staged==sync.Pending?"ECU · RAM · Flash pending":"USB · Pending…";
            }
            void Queue(){
                if(!follow||busy||syncBoard!=originalBoard||sync.Conflict||sync.Baseline==null)return;
                try{
                    byte[] data=Collect();
                    var engine=syncMaps[3].Pending??syncMaps[3].Baseline;
                    if(engine!=null&&engine[196]!=0&&(engine[196]==data[4]+1||engine[196]==data[5]+1))
                        throw new InvalidDataException("TPS ≠ MAP / λ");
                    sensorDraft=data;
                    sync.Pending=new byte[2031];data.CopyTo(sync.Pending,0);
                    sync.Changed=syncClock.ElapsedMilliseconds;sync.Retry=0;
                    Notify();
                }catch(Exception ex){sync.Pending=null;status.Text=ex.Message;}
            }
            foreach(var box in new[]{map,lambda,rail})box.SelectionChangeCommitted+=(_,_)=>Queue();
            foreach(var table in grids)table.CellEndEdit+=(_,_)=>Queue();
            sync.Notify+=Notify;
            form.Disposed+=(_,_)=>sync.Notify-=Notify;
            Notify();
            if(follow){local.Text=T("Close","Fechar");write.Enabled=false;}
        }
        form.ShowDialog(this);
    }
    internal static void VerifySensorProfile(){
        decimal[][] curves=[[500,10.123m,4500,300],[300,1.505m,2700,1,4800,.7m]];
        var profile=SensorProfile(10,0,2,curves);
        if(BinaryPrimitives.ReadUInt32BigEndian(profile.AsSpan(16))!=10123||
           BinaryPrimitives.ReadUInt32BigEndian(profile.AsSpan(140))!=1505||
           !SensorCurves(profile).SelectMany(a=>a).SequenceEqual(curves.SelectMany(a=>a)))throw new Exception("WB01 units");
        void Reject(Action action){try{action();}catch(InvalidDataException){return;}throw new Exception("WB01 validation");}
        Reject(()=>SensorProfile(0,0,2,curves));
        Reject(()=>SensorProfile(0,1,0,[curves[0],[0,1,100,2,300,1]]));
        Reject(()=>SensorProfile(0,1,0,[curves[0],[100,1,100,2]]));
        Reject(()=>SensorProfile(0,1,0,[curves[0],[100,1,200,1.0001m]]));
        var board=new ProteusUsb.Identity("0.1.50",new string('0',24));
        byte[] body=new byte[2056];"TNWBLIN1"u8.CopyTo(body);body[20]=5;profile.CopyTo(body,24);
        var frame=ProteusUsb.Frame(body);
        var record=ProteusUsb.DecodeSensors(board,frame);
        if(record.Revision!=5||!record.Data.SequenceEqual(profile))throw new Exception("WB01 USB");
        frame[30]^=1;Reject(()=>ProteusUsb.DecodeSensors(board,frame));
    }
}
