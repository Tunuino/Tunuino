namespace Tunuino;

internal sealed partial class StartWindow
{
    internal static decimal CubicCm(decimal inches) => Math.Round(inches * 16.387064m);
    internal static bool ValidAngles(decimal[] angles,int cycle) =>
        angles.Length > 0 && angles[0] == 0 && angles[^1] < cycle &&
        angles.Zip(angles.Skip(1),(a,b)=>a<b).All(x=>x);

    private Panel EnginePage()
    {
        var page = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Name = "enginePage" };
        var title = Caption(L("engine"),12,4,380,25);
        title.Font = new Font(Font.FontFamily,11,FontStyle.Bold);
        page.Controls.Add(title);
        var tips = new ToolTip();
        page.Disposed += (_,_) => tips.Dispose();

        Panel Section(string key)
        {
            var box = new Panel { BackColor = PanelColor, Width = 620 };
            var label = Caption(L(key),10,0,200,20);
            label.AutoSize = true;
            label.Padding = new Padding(5,1,7,0);
            box.Controls.Add(label);
            box.Paint += (_,e) => {
                using var pen = new Pen(Accent,1.4f);
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,9,box.Width-3,box.Height-11),new Size(7,7));
            };
            box.Resize += (_,_) => box.Invalidate();
            page.Controls.Add(box);
            return box;
        }
        var basic = Section("engine");
        var firing = Section("firing");
        var timing = Section("even");
        ComboBox Pick(string name,string[] items,int selected=0)
        {
            var field = Selector();
            field.Name = name;
            field.Width = 180;
            field.Items.AddRange(items);
            field.SelectedIndex = selected;
            return field;
        }
        NumericUpDown Number(string name,decimal value,int max,int digits=0) => new() {
            Name=name, Maximum=max, DecimalPlaces=digits, Value=value, Width=128,
            BorderStyle=BorderStyle.FixedSingle, BackColor=Color.WhiteSmoke
        };
        void Row(Panel box,int i,string text,Control field,string unit="",string? help=null)
        {
            var y=24+i*28;
            box.Controls.Add(Caption(text,12,y,171,23));
            var q=Caption("?",185,y,17,23);
            q.ForeColor=Color.DeepSkyBlue;
            q.Cursor=Cursors.Help;
            tips.SetToolTip(q,help ?? text+" "+unit);
            BindHelp(q,HelpTopic.Engine);
            box.Controls.Add(q);
            field.AccessibleName=text;
            field.Location=new Point(204,y);
            box.Controls.Add(field);
            if(unit.Length>0) {
                var label=Caption(unit,field.Right+6,y,48,23);
                label.Name=field.Name+"Unit";
                box.Controls.Add(label);
            }
        }
        var type = Pick("engineType",[L("four"),L("two"),L("rotary")]);
        var count = Pick("count",Enumerable.Range(1,12).Select(i=>i.ToString()).ToArray(),3);
        var cc = Number("cc",2000,100000);
        cc.Minimum=1;
        Row(basic,0,L("typeEngine"),type);
        Row(basic,1,L("count"),count);
        Row(basic,2,L("displacement"),cc,"cc");
        Row(basic,3,L("crank"),Number("rpm",300,65535),"rpm");
        var convert = new Button { Text=L("convert"), Bounds=new Rectangle(385,79,158,25),
            FlatStyle=FlatStyle.Flat, BackColor=Color.FromArgb(54,54,58) };
        basic.Controls.Add(convert);
        decimal displacement=cc.Value;
        bool changing=false;
        bool Imperial()=>prefs["volumeUnit"]=="US gal / in³";
        cc.ValueChanged+=(_,_)=>{ if(!changing) displacement=Imperial()?FrameworkApi.Clamp(CubicCm(cc.Value),1m,100000m):cc.Value; };
        void Volume()
        {
            changing=true;
            bool imperial=Imperial();
            cc.DecimalPlaces=imperial?3:0;
            cc.Minimum=imperial?0.061m:1m;
            cc.Maximum=imperial?Math.Round(100000m/16.387064m,3):100000m;
            cc.Value=imperial?Math.Round(displacement/16.387064m,3):displacement;
            basic.Controls["ccUnit"]!.Text=imperial?"in³":"cc";
            convert.Visible=!imperial;
            changing=false;
        }
        Volume();
        PreferencesChanged+=Volume;
        convert.Click += (_,_) => {
            using var dialog = new Form { Text=L("displacement"), ClientSize=new Size(255,60),
                FormBorderStyle=FormBorderStyle.FixedDialog, MaximizeBox=false, MinimizeBox=false,
                StartPosition=FormStartPosition.CenterParent,BackColor=PanelColor,ForeColor=ForeColor };
            var input=Number("inches",Math.Round(cc.Value/16.387064m,3),6103,3);
            input.Location=new Point(10,17);
            var ok=new Button {Text="OK",Location=new Point(178,16),DialogResult=DialogResult.OK,FlatStyle=FlatStyle.Flat};
            dialog.Controls.AddRange([input,Caption("in³",142,16,34,25),ok]);
            dialog.AcceptButton=ok;
            if(dialog.ShowDialog(this)==DialogResult.OK) cc.Value=FrameworkApi.Clamp(CubicCm(input.Value),1m,cc.Maximum);
        };
        var mode=Pick("angleMode",[L("automatic"),L("manual")]);
        Row(timing,0,L("calc"),mode);
        var error=Caption(L("invalid"),12,0,475,32);
        error.ForeColor=Color.Salmon;
        timing.Controls.Add(error);
        var cylinders=new List<ComboBox>();
        var angles=new List<NumericUpDown>();
        int N()=>count.SelectedIndex+1;
        int Cycle()=>type.SelectedIndex==1 ? 360 : 720;
        bool angleError=false;
        void LayoutSections()
        {
            int scale(int size)=>page.LogicalToDeviceUnits(size);
            int width=Math.Max(scale(560),page.ClientSize.Width-scale(29));
            int top=scale(30)+page.AutoScrollPosition.Y;
            void Place(Panel box,int height)
            {
                box.SetBounds(scale(12)+page.AutoScrollPosition.X,top,width,scale(height));
                top+=scale(height+5);
            }
            Place(basic,144);
            Place(firing,32+28*N());
            Place(timing,60+(mode.SelectedIndex==1?28*N():0)+(angleError?34:0));
        }
        void RefreshRows()
        {
            bool manual=mode.SelectedIndex==1;
            int countVisible=N();
            foreach(Control c in timing.Controls)
                if(c.Tag is int angleRow)c.Visible=manual&&angleRow<countVisible;
            foreach(Control c in firing.Controls)
                if(c.Tag is int firingRow)c.Visible=firingRow<countVisible;
            error.Top=page.LogicalToDeviceUnits(52+28*N());
            angleError=manual && !ValidAngles(angles.Take(N()).Select(a=>a.Value).ToArray(),Cycle());
            error.Visible=angleError;
            LayoutSections();
        }
        for(int i=0;i<12;i++)
        {
            var field=Pick("fire"+i,Enumerable.Range(1,12).Select(j=>L("cylinder")+" "+j).ToArray(),i);
            cylinders.Add(field);
            int before=firing.Controls.Count;
            Row(firing,i,L("order")+" "+(i+1),field,"",L("hint"));
            foreach(Control c in firing.Controls.Cast<Control>().Skip(before)) c.Tag=i;
            var angle=Number("angle"+i,0,720,2);
            angles.Add(angle);
            angle.Enabled=i!=0;
            before=timing.Controls.Count;
            Row(timing,i+1,L("angle")+" "+(i+1),angle,"°",L("invalid"));
            foreach(Control c in timing.Controls.Cast<Control>().Skip(before)) c.Tag=i;
        }
        bool resetting=false;
        void ResetOrder()
        {
            resetting=true;
            for(int i=0;i<N();i++)
            {
                var field=cylinders[i];
                field.Items.Clear();
                for(int j=1;j<=N();j++) field.Items.Add(L("cylinder")+" "+j);
                field.SelectedIndex=N()==4 ? new[]{0,2,3,1}[i] : i;
                angles[i].Value=Math.Round((decimal)i*Cycle()/N(),2);
            }
            resetting=false;
            RefreshRows();
        }
        ResetOrder();
        foreach(var field in cylinders)
        {
            int previous=field.SelectedIndex;
            field.SelectedIndexChanged += (_,_) => {
                int old=previous;
                previous=field.SelectedIndex;
                if(resetting || old<0 || previous<0) return;
                var other=cylinders.Take(N()).FirstOrDefault(c=>c!=field && c.SelectedIndex==field.SelectedIndex);
                if(other!=null) other.SelectedIndex=old;
            };
        }
        foreach(var angle in angles) angle.ValueChanged += (_,_) => {if(!resetting)RefreshRows();};
        count.SelectedIndexChanged += (_,_)=>ResetOrder();
        type.SelectedIndexChanged += (_,_)=>RefreshRows();
        mode.SelectedIndexChanged += (_,_)=>RefreshRows();
        // Apply final bounds before the page is shown; only model changes affect row visibility.
        page.ClientSizeChanged += (_,_)=> LayoutSections();
        return page;
    }
}