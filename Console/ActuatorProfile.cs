using System.Globalization;
namespace Tunuino;
internal sealed partial class StartWindow
{
    static void CheckActuators(byte[] p){
        if(p.Length!=2031||!p.AsSpan(0,4).SequenceEqual("IC01"u8)||p[4]!=1||p[5]!=1||
           p[6] is <2 or >12||p[7]!=0||p.Skip(224).Any(v=>v!=0))
            throw new InvalidDataException("IC01 · 2–12 voltage rows required");
        int flow=ProfileInt(p,8),pressure=ProfileInt(p,12),pulse=ProfileInt(p,16),dwell=ProfileInt(p,20);
        if(flow is <1 or >100000||pressure is <1 or >10000||pulse is <1 or >1000000||dwell is <1 or >1000000)
            throw new InvalidDataException("Check rated flow, differential pressure and time limits");
        for(int t=0;t<2;t++){
            int q=24+t*100,prev=0;
            if(ProfileInt(p,q)!=p[6])throw new InvalidDataException("IC01 curve length");
            for(int i=0;i<12;i++){
                int x=ProfileInt(p,q+4+8*i),y=ProfileInt(p,q+8+8*i);
                if(i>=p[6]&&x==0&&y==0)continue;
                if(i>=p[6]||x<=prev||x>32000||x!=ProfileInt(p,28+i*8)||
                    (t==0?y<0||y>=pulse:y<=0||y>dwell))
                    throw new InvalidDataException($"Row {i+1} · check ascending voltage, dead time and dwell limits");
                prev=x;
            }
        }
    }
    internal static void VerifyActuators(){
        var b=new byte[2031];"IC01"u8.CopyTo(b);b[4]=b[5]=1;b[6]=2;
        ProfilePut(b,8,480);ProfilePut(b,12,300);ProfilePut(b,16,12000);ProfilePut(b,20,3300);
        foreach(int q in new[]{24,124}){
            ProfilePut(b,q,2);ProfilePut(b,q+4,10000);ProfilePut(b,q+8,2200);
            ProfilePut(b,q+12,14000);ProfilePut(b,q+16,1100);
        }
        CheckActuators(b);
        foreach(int i in new[]{5,6,8,12,28,36,128,132,224}){
            byte old=b[i];b[i]=255;
            try{CheckActuators(b);throw new Exception("Invalid IC01 accepted");}catch(InvalidDataException){}
            b[i]=old;
        }
    }
    void EditActuators(){
        using var form=new Form{Text="Proteus v0.7 · Injectors / coils",ClientSize=new Size(660,586),
            BackColor=Color.FromArgb(31,31,34),ForeColor=Color.White,StartPosition=FormStartPosition.CenterParent,
            ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false};
        Label LabelAt(string text,int x,int y,int w,int h){
            var l=new Label{Text=text,Left=x,Top=y,Width=w,Height=h,TextAlign=ContentAlignment.MiddleLeft};
            form.Controls.Add(l);return l;
        }
        LabelAt("IC01 · One saturated injector per cylinder · Active-high logic ignition only\r\nUse rated flow at the actual fixed differential pressure. Engine outputs remain inhibited.",14,6,636,44).ForeColor=Color.Gold;
        string[] labels={"Flow (cc/min)","Differential (kPa)","Max pulse (ms)","Max dwell (ms)"};
        var boxes=new TextBox[4];
        for(int i=0;i<4;i++){
            int x=14+(i%2)*320,y=58+(i/2)*30;
            LabelAt(labels[i],x,y,155,24);
            boxes[i]=new TextBox{Left=x+158,Top=y,Width=135,TextAlign=HorizontalAlignment.Center};
            form.Controls.Add(boxes[i]);
        }
        LabelAt("Manufacturer curves · 2–12 complete rows · Increasing voltage · No extrapolation",14,117,625,23);
        var table=new DataGridView{Left=14,Top=144,Width=632,Height=311,AllowUserToAddRows=false,
            AllowUserToDeleteRows=false,AllowUserToResizeRows=false,RowHeadersVisible=false,
            BackgroundColor=Color.FromArgb(48,48,50),AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
        table.DefaultCellStyle.ForeColor=Color.Black;
        table.DefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleCenter;
        foreach(string title in new[]{"Battery (V)","Injector dead time (ms)","Coil dwell (ms)"}){
            int col=table.Columns.Add("ic"+table.Columns.Count,title);
            table.Columns[col].SortMode=DataGridViewColumnSortMode.NotSortable;
        }
        table.Rows.Add(12);form.Controls.Add(table);
        var status=LabelAt("Read the ECU profile before editing · Firmware 0.1.61+",14,460,630,56);
        Button ActionButton(string title,int x){
            var button=new Button{Text=title,Left=x,Top=530,Width=195,Height=34,FlatStyle=FlatStyle.Flat};
            form.Controls.Add(button);return button;
        }
        var read=ActionButton("ECU → PC",14);var save=ActionButton("Save to ECU",230);
        var close=ActionButton("Close",450);close.Click+=(_,_)=>form.Close();
        bool busy=false;
        ProteusUsb.Identity? source=null;byte[]? original=null;
        void Enable(bool value){
            busy=!value;close.Enabled=read.Enabled=value;
            save.Enabled=table.Enabled=value&&original!=null;
            foreach(var box in boxes)box.Enabled=save.Enabled;
        }
        Enable(true);
        form.FormClosing+=(_,e)=>{if(busy&&e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
        int Number(string? text,int scale){
            if(!decimal.TryParse((text??"").Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var n)||
               n>1000000||n*scale!=decimal.Truncate(n*scale))throw new InvalidDataException("Enter whole cc/min and kPa, up to 3 decimals for volts and ms");
            return checked((int)(n*scale));
        }
        byte[] CaptureIc(){
            table.EndEdit();
            var b=new byte[2031];"IC01"u8.CopyTo(b);b[4]=b[5]=1;
            for(int i=0;i<4;i++)ProfilePut(b,8+i*4,Number(boxes[i].Text,i<2?1:1000));
            for(int row=0;row<12;row++){
                string? Cell(int j)=>table[j,row].Value?.ToString();
                if(Enumerable.Range(0,3).All(j=>string.IsNullOrWhiteSpace(Cell(j))))continue;
                int at=28+8*b[6]++;
                ProfilePut(b,at,Number(Cell(0),1000));ProfilePut(b,at+100,ProfileInt(b,at));
                ProfilePut(b,at+4,Number(Cell(1),1000));ProfilePut(b,at+104,Number(Cell(2),1000));
            }
            ProfilePut(b,24,b[6]);ProfilePut(b,124,b[6]);CheckActuators(b);return b;
        }
        async Task Transfer(bool writing){
            var board=target;
            if(busy||board==null||Flashing||!Version.TryParse(board.Firmware,out var version)||version<new Version(0,1,61)){
                status.Text="Connect Proteus v0.7 with firmware 0.1.61+";return;
            }
            if(!writing&&original!=null&&MessageBox.Show(form,"Replace editor values from ECU?","IC01",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            try{
                if(writing){
                    var data=CaptureIc();var before=original;
                    if(source!=board||before==null)throw new IOException("Read this ECU first");
                    if(MessageBox.Show(form,"Save IC01 permanently on "+board.Serial+"? Engine must be stopped.","IC01",
                        MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                    Enable(false);status.Text="Saving and checking ECU readback…";
                    bool ok=await Task.Run(()=>Usb.SyncMap(board,5,before,data,false)||Usb.SyncMap(board,5,before,data,true));
                    if(!ok||board!=target)throw new IOException("Save not confirmed. Read ECU again.");
                    original=data;status.Text="IC01 saved and verified · Engine outputs inhibited";return;
                }
                Enable(false);status.Text="Reading IC01…";
                var b=(await Task.Run(()=>Usb.SyncRead(board,5))).Data;
                if(board!=target)throw new IOException("ECU changed");
                bool blank=b.All(k=>k==0);
                if(!blank)CheckActuators(b);
                string Show(int pos,int scale=1000)=>(ProfileInt(b,pos)/(decimal)scale).ToString("0.###");
                for(int i=0;i<4;i++)boxes[i].Text=blank?"":Show(8+4*i,i<2?1:1000);
                for(int row=0;row<12;row++)for(int col=0;col<3;col++)
                    table[col,row].Value=row<b[6]?Show(28+8*row+(col==0?0:col==1?4:104)):null;
                original=b;source=board;status.Text=board.Serial+(blank?" · No profile. Enter manufacturer data.":" · IC01 read from ECU");
            }catch(Exception e){status.Text=e.Message;}
            finally{Enable(true);}
        }
        read.Click+=async (_,_)=>await Transfer(false);
        save.Click+=async (_,_)=>await Transfer(true);
        form.ShowDialog(this);
    }
}
