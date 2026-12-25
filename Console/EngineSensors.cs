using System.Buffers.Binary;
using System.Globalization;
namespace Tunuino;
internal sealed partial class StartWindow
{
    static int ProfileInt(byte[] b,int at)=>BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(at));
    static void ProfilePut(byte[] b,int at,int v)=>BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(at),v);
    static void CheckEngineProfile(byte[] b){
        if(b.Length!=2031||!b.AsSpan(0,4).SequenceEqual("ES01"u8)||b[4]>1||b[5] is <1 or >12||b[6]>1||
           b[67]!=0||ProfileInt(b,68) is <1 or >100000||ProfileInt(b,72) is <0 or >65535||b.Skip(256).Any(k=>k!=0))
            throw new InvalidDataException("ES01 · 2/4 stroke · 1–12 cylinders");
        var plan=ProteusUsb.CylinderPlan(b[4],b.Skip(7).Take(b[5]).Select(i=>(int)i).ToArray(),
            b[6]==0?null:Enumerable.Range(0,b[5]).Select(i=>ProfileInt(b,19+4*i)/100m).ToArray());
        if(!b.AsSpan(4,63).SequenceEqual(plan))throw new InvalidDataException("Firing order / TDC");
        if(b[76]!=0&&b[76]==b[136])throw new InvalidDataException("CLT ≠ IAT");
        for(int j=0;j<3;j++){
            int p=76+60*j,pin=b[p],n=b[p+1];
            if(pin==0&&b.Skip(p).Take(60).All(v=>v==0))continue;
            if((j==2?(pin<1||pin>11):(pin<12||pin>15))||n<2||n>7||b[p+2]!=0||b[p+3]!=0||
                b.Skip(p+4+8*n).Take(56-8*n).Any(v=>v!=0))throw new InvalidDataException("CLT / IAT / TPS · 2–7 points");
            int prev=-1,last=0,sign=0;
            for(int i=0;i<n;i++){
                int x=ProfileInt(b,p+4+8*i),y=ProfileInt(b,p+8+8*i);
                if(x<=prev||(j==2?x>5000:x<1||x>10000000)||(j==2?y<0||y>1000:y< -1000||y>3000)||
                   i>0&&(y==last||i>1&&Math.Sign(y-last)!=sign))throw new InvalidDataException("CLT / IAT / TPS · X ↑ · Y ↑/↓");
                sign=Math.Sign(y-last);prev=x;last=y;
            }
        }
    }
    void EditEngineSensors(byte[] original,Action<byte[]> apply){
        using var form=new Form{Text="Proteus · CLT / IAT / TPS",ClientSize=new Size(716,330),Font=Font,BackColor=PanelColor,
            ForeColor=Color.White,StartPosition=FormStartPosition.CenterParent,AutoScroll=true};
        var pins=new ComboBox[3];var tables=new DataGridView[3];
        for(int j=0;j<3;j++){
            int p=76+j*60,x=10+234*j;
            form.Controls.Add(new Label{Left=x,Top=10,Width=220,Text=j==0?"CLT · Coolant":j==1?"IAT · Intake air":"TPS · Throttle"});
            var pin=pins[j]=new ComboBox{Left=x,Top=34,Width=220,DropDownStyle=ComboBoxStyle.DropDownList};
            pin.Items.Add("Off");
            foreach(int k in Enumerable.Range(1,j==2?11:4))pin.Items.Add((j==2?"AV":"AT")+k);
            pin.SelectedIndex=original[p]==0?0:original[p]-(j==2?0:11);
            var grid=tables[j]=new DataGridView{Left=x,Top=68,Width=220,Height=205,AllowUserToAddRows=false,
                AllowUserToDeleteRows=false,RowHeadersVisible=false,ForeColor=Color.Black,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
            grid.Columns.Add("X",j==2?"mV":"Ω");grid.Columns.Add("Y",j==2?"%":"°C");
            foreach(DataGridViewColumn col in grid.Columns)col.SortMode=DataGridViewColumnSortMode.NotSortable;
            grid.DefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleCenter;
            grid.Rows.Add(7);
            for(int i=0;i<original[p+1];i++){
                grid[0,i].Value=ProfileInt(original,p+4+i*8);
                grid[1,i].Value=ProfileInt(original,p+8+i*8)/10m;
            }
            form.Controls.AddRange([pin,grid]);
        }
        var ok=new Button{Text="OK",Left=596,Top=286,Width=98,Height=31,FlatStyle=FlatStyle.Flat};
        form.Controls.Add(ok);
        form.Controls.Add(new Label{Text="2–7 points · Ω / mV ↑ · 0.1 °C / 0.1 %",Left=10,Top=293,Width=560});
        ok.Click+=(_,_)=>{
            try{
                var b=(byte[])original.Clone();Array.Clear(b,76,180);
                for(int j=0;j<3;j++){
                    int p=76+60*j,k=pins[j].SelectedIndex;
                    if(k==0)continue;
                    b[p]=(byte)(j==2?k:k+11);
                    var grid=tables[j];grid.EndEdit();
                    for(int i=0;i<7;i++){
                        string Cell(int col)=>(grid[col,i].Value?.ToString()??"").Trim().Replace(',','.');
                        if(Cell(0)==""&&Cell(1)=="")continue;
                        int pos=p+4+8*b[p+1]++;
                        ProfilePut(b,pos,int.Parse(Cell(0),CultureInfo.InvariantCulture));
                        decimal v=decimal.Parse(Cell(1),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture)*10;
                        if(v!=decimal.Truncate(v))throw new InvalidDataException("0.1 °C / 0.1 %");
                        ProfilePut(b,pos+4,checked((int)v));
                    }
                }
                CheckEngineProfile(b);
                var wb=syncMaps[4].Pending??syncMaps[4].Baseline;
                if(b[196]!=0&&wb!=null&&wb[0]!=0&&(wb[4]+1==b[196]||wb[5]+1==b[196]))throw new InvalidDataException("TPS ≠ MAP / λ");
                apply(b);form.Close();
            }catch(Exception ex){MessageBox.Show(form,ex.Message);}
        };
        form.ShowDialog(this);
    }
    internal static void VerifyEngineProfile(){
        var b=new byte[2031];"ES01"u8.CopyTo(b);
        ProteusUsb.CylinderPlan(0,[1,3,4,2],null).CopyTo(b,4);
        ProfilePut(b,68,2000);ProfilePut(b,72,300);
        b[76]=12;b[77]=2;ProfilePut(b,80,100);ProfilePut(b,84,900);ProfilePut(b,88,1100);ProfilePut(b,92,-100);
        CheckEngineProfile(b);
        foreach(int pos in new[]{5,7,77,136,196,256}){
            byte old=b[pos];b[pos]=255;
            try{CheckEngineProfile(b);throw new Exception("Invalid ES01");}catch(InvalidDataException){}
            b[pos]=old;
        }
    }
}