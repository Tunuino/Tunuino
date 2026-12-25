using System.Buffers.Binary;
namespace Tunuino;
internal sealed partial class ProteusUsb
{
    internal record TuneRecord(uint Revision,byte[] Data);
    internal static TuneRecord DecodeTune(Identity board,int id,byte[] reply){
        if(reply.Length!=BodySize+6 || BinaryPrimitives.ReadUInt16BigEndian(reply)!=BodySize)
            throw new InvalidDataException("Map frame");
        var body=reply.AsSpan(2,BodySize);
        if(!body.StartsWith("TNTMLIN1"u8)||FrameworkApi.ToHexString(body.Slice(8,12))!=board.Serial||
           Crc(body)!=BinaryPrimitives.ReadUInt32BigEndian(reply.AsSpan(BodySize+2))||body[24]!=id)
            throw new InvalidDataException("Map USB · UID / CRC / revision / ECU state");
        return new(BinaryPrimitives.ReadUInt32LittleEndian(body[20..]),body[25..].ToArray());
    }
    internal TuneRecord TuneTransfer(Identity board,int id,TuneRecord? edit=null){
        lock(gate){
            if(id<0||id>2||Poll().Board!=board||port==null||!Version.TryParse(board.Firmware,out var version)||version<new Version(0,1,48))
                throw new IOException("Proteus 0.1.48+");
            byte[] request=new byte[BodySize];
            "TNTMGET1"u8.CopyTo(request);
            FrameworkApi.FromHexString(board.Serial).CopyTo(request,8);request[24]=(byte)id;
            if(edit==null)return DecodeTune(board,id,Query(port,request,BodySize+6,6000));
            if(edit.Data.Length!=BodySize-25)throw new InvalidDataException();
            byte[] put=(byte[])request.Clone();
            "TNTMPUT1"u8.CopyTo(put);
            BinaryPrimitives.WriteUInt32LittleEndian(put.AsSpan(20),edit.Revision);
            edit.Data.CopyTo(put,25);
            var ack=DecodeTune(board,id,Query(port,put,BodySize+6,8000));
            var check=DecodeTune(board,id,Query(port,request,BodySize+6,6000));
            if(ack.Revision!=check.Revision||!edit.Data.SequenceEqual(ack.Data)||!edit.Data.SequenceEqual(check.Data))
                throw new InvalidDataException("Map readback");
            return check;
        }
    }
}

internal sealed partial class StartWindow
{
    private static decimal MapFactor(int id)=>id==0?10m:id==1?1000m:100m;
    private static byte[] EncodeMain(int id,decimal[] x,decimal[] y,decimal[] screen){
        if(x.Length is <1 or >20||y.Length is <1 or >20||screen.Length!=x.Length*y.Length)
            throw new InvalidDataException("Map size");
        var bytes=new byte[2031];int at=0;
        void Put(decimal v){
            if(v!=decimal.Truncate(v))throw new InvalidDataException("Map precision");
            BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(at),checked((int)v));at+=4;
        }
        Put(x.Length);Put(y.Length);
        foreach(decimal v in x)Put(v);
        foreach(decimal v in y)Put(v*1000);
        for(int j=y.Length-1;j>=0;j--)
            for(int i=0;i<x.Length;i++)Put(screen[j*x.Length+i]*MapFactor(id));
        DecodeMain(id,x.Length,y.Length,bytes);
        return bytes;
    }
    private static decimal[] DecodeMain(int id,int nx,int ny,byte[] bytes){
        int at=0;
        int Next(){at+=4;return BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(at-4));}
        if(bytes.Length!=2031||Next()!=nx||Next()!=ny)throw new InvalidDataException("Map dimensions · "+nx+" × "+ny);
        var values=new decimal[nx+ny+nx*ny];
        for(int i=0;i<nx+ny;i++){
            int n=Next();
            decimal v=n/(i<nx?1m:1000m);
            if(v<0||v>(i<nx?30000:5000)||(i!=0&&i!=nx&&v<=values[i-1])||(i>=nx&&n%100!=0))
                throw new InvalidDataException("RPM / MAP");
            values[i]=v;
        }
        for(int j=ny-1;j>=0;j--)for(int i=0;i<nx;i++){
            int n=Next();
            if(id==0?(n<1||n>5000):id==1?(n<500||n>1500):(n< -18000||n>18000||n%10!=0))
                throw new InvalidDataException("VE 0.1–500% · Lambda 0.500–1.500 · BTDC ±180°");
            values[nx+ny+j*nx+i]=n/MapFactor(id);
        }
        if(bytes.Skip(at).Any(b=>b!=0))throw new InvalidDataException("Map padding");
        return values;
    }
    private void BindMainTable(Panel page,Panel scroll,Label status,string lang,string name,int id,NumericUpDown[] x,NumericUpDown[] y,NumericUpDown[] cells,Action<decimal[]> apply){
        bool running=false;
        string T(string en,string pt,string de,string fr)=>lang switch{"pt"=>pt,"de"=>de,"fr"=>fr,_=>en};
        decimal[] Get(NumericUpDown[] row)=>row.Select(n=>n.Value).ToArray();
        var session=syncMaps[id];
        bool linked=false;
        string original=status.Text;
        byte[] Capture()=>EncodeMain(id,Get(x),Get(y),Get(cells));
        void State(){
            if(page.IsDisposed||running||!scroll.Enabled)return;
            linked=false;
            if(syncBoard==null){status.Text=original;return;}
            if(session.Conflict){status.Text=T("Sync paused · Check ECU · Ctrl+R read / Ctrl+S save","Sincronização suspensa · Verifica a ECU · Ctrl+R ler / Ctrl+S gravar","Sync angehalten · Strg+R lesen / Strg+S speichern","Synchro suspendue · Ctrl+R lire / Ctrl+S enregistrer");return;}
            if(session.Checking||session.Baseline==null){status.Text="USB · "+name+"…";return;}
            try{
                var local=Capture();
                if(!local.SequenceEqual(session.Pending??session.Baseline)){
                    status.Text=T("PC and ECU differ · Ctrl+R use ECU / Ctrl+S use PC","PC e ECU diferentes · Ctrl+R usar ECU / Ctrl+S usar PC","PC und ECU verschieden · Strg+R ECU / Strg+S PC","PC et ECU différents · Ctrl+R ECU / Ctrl+S PC");return;
                }
                linked=true;
                status.Text=session.Pending==null?T("ECU · Synced · Automatic save","ECU · Sincronizado · Gravação automática","ECU · Synchronisiert · Automatisch speichern","ECU · Synchronisé · Enregistrement automatique"):
                    session.Staged==session.Pending?T("ECU RAM · Flash pending until engine stops","RAM da ECU · Gravação pendente até o motor parar","ECU RAM · Speichern bei Motorstillstand","RAM ECU · En attente de l’arrêt moteur"):
                    T("Sync pending…","Sincronização pendente…","Synchronisierung läuft…","Synchronisation en cours…");
            }catch(Exception ex){status.Text=ex.Message;}
        }
        void Changed(object? sender,EventArgs args){
            if(running||!linked||syncBoard==null||session.Baseline==null||session.Conflict||!page.Visible||!scroll.Enabled)return;
            try{
                session.Pending=Capture();
                session.Changed=syncClock.ElapsedMilliseconds;session.Retry=0;
                status.Text="USB · "+name+"…";
            }catch(Exception ex){
                session.Pending=null;status.Text=ex.Message;
            }
        }
        session.Notify+=State;
        foreach(var n in x.Concat(y).Concat(cells))n.ValueChanged+=Changed;
        page.VisibleChanged+=(_,_)=>{if(page.Visible)State();};
        page.Disposed+=(_,_)=>session.Notify-=State;
        State();
        async void Transfer(object? sender,KeyEventArgs e){
            if(e.Handled||!page.Visible||!page.Enabled||!scroll.Enabled||!e.Control||e.Alt||e.Shift||e.KeyCode is not (Keys.S or Keys.R))return;
            e.SuppressKeyPress=true;
            var board=target;
            if(running||Flashing||session.Busy||session.Checking)return;
            int epoch=syncEpoch;
            if(board==null||!Version.TryParse(board.Firmware,out var version)||version<new Version(0,1,48)){
                MessageBox.Show(this,"Proteus v0.7 · Firmware 0.1.48+ USB",name);return;
            }
            bool save=e.KeyCode==Keys.S;
            bool Current()=>epoch==syncEpoch&&!IsDisposed&&!page.IsDisposed&&page.Visible&&target==board&&!Flashing;
            running=true;session.Busy=true;
            try{
                if(!Validate())return;
                var all=x.Concat(y).Concat(cells).ToArray();
                var before=Get(all);
                var data=save?EncodeMain(id,Get(x),Get(y),Get(cells)):null;
                var record=await Task.Run(()=>Usb.TuneTransfer(board,id));
                if(!Current()||!before.SequenceEqual(Get(all)))return;
                if(!save&&record.Data.All(b=>b==0)){
                    MessageBox.Show(this,T("No stored map","Mapa por gravar","Keine Tabelle gespeichert","Aucune table enregistrée"),name);return;
                }
                var next=save?null:DecodeMain(id,x.Length,y.Length,record.Data);
                string question=save?T("Save this map to ECU flash?","Gravar este mapa na ECU?","Tabelle im Steuergerät speichern?","Enregistrer cette table dans le calculateur?"):
                    T("Replace local map from ECU?","Substituir o mapa local pelo da ECU?","Lokale Tabelle aus dem Steuergerät ersetzen?","Remplacer la table locale par celle du calculateur?");
                if(MessageBox.Show(this,board.Serial+" · "+record.Revision+"\n"+question,name,MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes||!Current())return;
                if(save){
                    scroll.Enabled=false;
                    var check=await Task.Run(()=>Usb.TuneTransfer(board,id,new(record.Revision,data!)));
                    if(Current()){session.Baseline=check.Data;session.Pending=session.Staged=null;session.Conflict=false;}
                    if(Current())MessageBox.Show(this,T("Saved and verified","Gravado e verificado","Gespeichert und geprüft","Enregistré et vérifié")+" · "+check.Revision,name);
                }else {
                    if(session.Staged!=null){
                        var restored=await Task.Run(()=>Usb.SyncMap(board,id,record.Data,record.Data,false));
                        if(!Current()||!restored)return;
                    }
                    apply(next!);
                    session.Baseline=record.Data;session.Pending=session.Staged=null;session.Conflict=false;
                }
            }catch(Exception ex){
                if(Current())MessageBox.Show(this,T("Operation not confirmed","Operação não confirmada","Vorgang nicht bestätigt","Opération non confirmée")+"\n"+ex.Message,name);
            }finally{if(!scroll.IsDisposed)scroll.Enabled=true;running=false;if(epoch==syncEpoch)session.Busy=false;State();}
        }
        KeyDown+=Transfer;
        page.Disposed+=(_,_)=>KeyDown-=Transfer;
    }
    internal static void VerifyMainStorage(){
        for(int i=0;i<3;i++){
            decimal[] x=[800,1500,3300],y=[20,99.9m];
            decimal[] v=i==0?[90,100.1m,80,40,44,55]:i==1?[.875m,.88m,.95m,1,1,1]:[-5,12,34.5m,7,9,10];
            var bytes=EncodeMain(i,x,y,v);
            if(BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(28))!=v[3]*MapFactor(i)||
               !DecodeMain(i,3,2,bytes).SequenceEqual(x.Concat(y).Concat(v)))throw new InvalidDataException("Map orientation");
            var board=new ProteusUsb.Identity("0.1.48",new string('0',24));
            byte[] body=new byte[2056];"TNTMLIN1"u8.CopyTo(body);body[24]=(byte)i;bytes.CopyTo(body,25);
            var reply=ProteusUsb.Frame(body);
            if(!ProteusUsb.DecodeTune(board,i,reply).Data.SequenceEqual(bytes))throw new InvalidDataException("Map reply");
            if(!ProteusUsb.SyncReply(board,i,reply,bytes))throw new Exception("Flash ACK");
            "TNRMLIN1"u8.CopyTo(body);
            reply=ProteusUsb.Frame(body);
            if(ProteusUsb.SyncReply(board,i,reply,bytes))throw new Exception("RAM ACK");
            reply[100]^=1;
            try{ProteusUsb.SyncReply(board,i,reply,bytes);throw new Exception("Sync CRC");}catch(IOException){}
            try{ProteusUsb.DecodeTune(board,i,reply);throw new Exception("Map CRC");}catch(InvalidDataException){}
        }
    }
}