using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel InputSummaryPage(){
        var page=new Panel{Name="inputSummaryPage",Text="Input Summary",Dock=DockStyle.Fill,Visible=false};
        var title=Caption(page.Text,0,0,500,26);
        title.Padding=new Padding(12,0,0,0);title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);title.Dock=DockStyle.Top;
        var scroll=new Panel{AutoScroll=true,Dock=DockStyle.Fill};
        page.Controls.AddRange([scroll,title]);
        var box=new Panel{BackColor=PanelColor,Left=10,Top=4,Width=790};
        var label=Caption("Summary of used inputs",10,0,230,18);
        label.AutoSize=true;label.Padding=new Padding(5,0,5,0);
        box.Controls.Add(label);
        box.Paint+=(_,e)=>{
            using var pen=new Pen(Accent,1.4f);
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,8,box.Width-3,box.Height-10),new Size(7,7));
        };
        scroll.Controls.Add(box);
        scroll.Resize+=(_,_)=>{box.Width=Math.Max(790,scroll.ClientSize.Width-28);box.Invalidate();};
        var grid=new DataGridView{Name="usedInputs",Left=19,Top=25,Width=750,ReadOnly=true,
            RowHeadersVisible=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
            AllowUserToResizeRows=false,AllowUserToResizeColumns=false,MultiSelect=false,
            ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight=21,BorderStyle=BorderStyle.None,GridColor=Color.LightGray,
            BackgroundColor=PanelColor,ScrollBars=ScrollBars.None,EnableHeadersVisualStyles=false};
        grid.DefaultCellStyle.ForeColor=Color.Black;
        grid.DefaultCellStyle.BackColor=Color.White;
        grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.Black;
        grid.ColumnHeadersDefaultCellStyle.BackColor=Color.LightGray;
        grid.RowTemplate.Height=21;
        grid.Columns.Add("channel","Name");grid.Columns.Add("function","Function");grid.Columns.Add("setting","Setting");
        grid.Columns.Add(new DataGridViewButtonColumn{Name="disable",HeaderText="Disable",Text="Disable input",UseColumnTextForButtonValue=true,
            DefaultCellStyle=new DataGridViewCellStyle{Alignment=DataGridViewContentAlignment.MiddleLeft,ForeColor=Color.Black,BackColor=Color.Gainsboro}});
        int[] widths=[250,238,114,148];
        foreach(DataGridViewColumn col in grid.Columns){col.Width=widths[col.Index];col.SortMode=DataGridViewColumnSortMode.NotSortable;}
        box.Controls.Add(grid);
        var defaults=new OpenBoostData();
        void RefreshRows(){
            grid.Rows.Clear();
            bool failed=false;
            void Source(string file,Action<Dictionary<string,decimal>,Action<string,string,string,string>> list){
                var path=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,file+".json");
                bool sensors=file=="input-summary";
                if(!sensors&&!File.Exists(path))return;
                try{
                    string? original=File.Exists(path)?File.ReadAllText(path):null;
                    var state=original==null?defaults:JsonSerializer.Deserialize<OpenBoostData>(original);
                    if(state?.Values==null)throw new InvalidDataException();
                    void Add(string key,string name,string function,string setting){
                        var row=grid.Rows[grid.Rows.Add(name,function,setting)];
                        row.Tag=(Action)(()=>{
                            if(path==null){state.Values[key]=0;return;}
                            if((File.Exists(path)?File.ReadAllText(path):null)!=original)throw new IOException();
                            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                            state.Values[key]=0;
                            try{File.WriteAllText(temp,JsonSerializer.Serialize(state));FrameworkApi.Move(temp,path,true);}
                            finally{if(File.Exists(temp))File.Delete(temp);}
                        });
                    }
                    list(state.Values,Add);
                }catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException){failed=true;}
            }
            Source("input-summary",(v,add)=>{
                if(v.GetValueOrDefault("clt",1)!=0)add("clt","Coolant temperature sensor (CLT)","Temperature sensor, Bosch NTC","");
                if(v.GetValueOrDefault("iat",1)!=0)add("iat","Intake air temperature sensor (IAT)","Temperature sensor, Bosch NTC","");
            });
            void Functions(string file,Action<Action<string,string,string[],string,int>> register){
                Source(file,(v,add)=>register((key,name,options,gate,initial)=>{
                    if(gate!=""&&v.GetValueOrDefault(gate,initial)==0)return;
                    decimal index=v.GetValueOrDefault(key);
                    if(index>0&&index<options.Length&&index==decimal.Truncate(index))add(key,name,options[(int)index],"");
                }));
            }
            for(int i=1;i<=AnalogPins.Length;i++)Source($"analog-input-{i}",(v,add)=>{
                void Include(string key,string[] list){
                    decimal n=v.GetValueOrDefault(key);
                    if(n>0&&n<list.Length&&decimal.Truncate(n)==n)add(key,$"AIN {i}",list[(int)n],AnalogPins[i-1].Connector);
                }
                if(v.GetValueOrDefault("aiMode")==0)Include("aiFunction",AnalogFunctions);
                else{
                    Include("aiDigital",AnalogDigital);
                    if(v.GetValueOrDefault("aiLatch")==3)Include("aiDigital2",AnalogDigital);
                }
            });
            Source("egt-sensors",(v,add)=>{
                for(int i=1;i<=8;i++){
                    string key="egtInput"+i;
                    decimal role=v.GetValueOrDefault(key);
                    if(role is 1 or 2)add(key,$"EGT input {i}",role==1?"EGT Sensor":"User input",
                        v.GetValueOrDefault(key+"Type")==1?"Type N":"Type K");
                }
            });
            for(int i=1;i<=PulsePins.Length;i++)Source($"pulse-input-{i}",(v,add)=>{
                var pin=PulsePins[i-1];
                int id=PulseIndex(pin,v.GetValueOrDefault("pulseFunction"));
                if(id>0)add("pulseFunction",$"Pulse {i}",PulseFunctions[id],pin.Connector);
            });
            for(int i=1;i<=36;i++)Functions($"can-input-{i}",add=>{
                add("ciDestination",$"CAN input value {i}",CanAnalogDestinations,"ciEnable",0);
                for(int j=1;j<=2;j++)add("ciFunction"+j,$"CAN input value {i}, DIN {j}",CanDigitalFunctions,"ciEnable",0);
            });
            for(int i=1;i<=24;i++)Functions($"internal-output-{i}",add=>{
                add("ioInput",$"Internal output {i}",CanDigitalFunctions,"ioEnabled",1);
                add("ioAdditional",$"Internal output {i} (additional)",CanDigitalFunctions,"ioEnabled",1);
            });
            Functions("internal-output-25",add=>{
                for(int i=1;i<=6;i++)add("viAction"+i,$"Virtual Input {i}",CanDigitalFunctions,"viSource"+i,0);
            });
            Functions("user-scripts-2",add=>{
                for(int i=1;i<=12;i++){
                    add("usDIN"+i,$"Script controlled DIN Function {i}",CanDigitalFunctions,"",0);
                    add("usAIN"+i,$"Script controlled AIN Function {i}",ScriptAnalog,"",0);
                }
            });
            for(int i=1;i<=20;i++)Functions($"user-table-{i}",add=>add("utAnalog",$"User table {i}",ScriptAnalog,"utEnable",0));
            grid.CurrentCell=null;
            grid.Height=grid.ColumnHeadersHeight+grid.RowCount*grid.RowTemplate.Height;
            box.Height=grid.Bottom+10;
            if(failed)MessageBox.Show(this,L("revError"));
        }
        void Disable(int index){
            if(index<0||index>=grid.RowCount||grid.Rows[index].Tag is not Action disable)return;
            try{disable();}catch(Exception e)when(e is IOException or UnauthorizedAccessException){MessageBox.Show(this,L("revError"));}
            RefreshRows();
        }
        grid.CellContentClick+=(_,e)=>{if(e.ColumnIndex==3)Disable(e.RowIndex);};
        page.VisibleChanged+=(_,_)=>{if(page.Visible)RefreshRows();};
        return page;
    }
}
