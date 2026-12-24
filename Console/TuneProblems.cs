namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel TuneProblemsPage(Panel header,Label connection,Label brand,Action navigate,out Action<List<TuneIssue>> showProblem)
    {
        var alert=new Button {
            Name="configurationAlert",Text=L("tp2"),FlatStyle=FlatStyle.Flat,
            Cursor=Cursors.Hand,TextAlign=ContentAlignment.MiddleLeft,Visible=false,
            ForeColor=Color.Red,UseVisualStyleBackColor=false,BackColor=header.BackColor,
            AutoEllipsis=true,UseMnemonic=false,TabStop=true
        };
        alert.FlatAppearance.BorderSize=0;
        header.Controls.Add(alert);
        bool hasProblem=false;
        void AlignAlert(){
            int width=header.ClientSize.Width-brand.Width;
            int desired=TextRenderer.MeasureText(alert.Text,alert.Font).Width+24;
            connection.Width=!hasProblem?210:FrameworkApi.Clamp(width-connection.Left-desired,110,210);
            alert.SetBounds(connection.Right+4,0,Math.Max(1,width-connection.Right-4),header.Height);
        }
        header.Resize+=(_,_)=>AlignAlert();
        alert.FontChanged+=(_,_)=>AlignAlert();
        AlignAlert();
        alert.Click+=(_,_)=>navigate();
        var blink=new System.Windows.Forms.Timer {Interval=550};
        blink.Tick+=(_,_)=>alert.ForeColor=alert.ForeColor==Color.Red?Color.FromArgb(141,42,42):Color.Red;
        alert.Disposed+=(_,_)=>blink.Dispose();

        var page=new Panel {Name="tuneProblems",Dock=DockStyle.Fill,Visible=false,Padding=new Padding(10,0,12,16)};
        var title=Caption(L("tp1"),0,0,500,26);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var box=new Panel {Dock=DockStyle.Fill,BackColor=PanelColor,Padding=new Padding(10,24,10,10)};
        var caption=Caption(L("tp3"),10,0,200,18);
        caption.AutoSize=true;caption.Padding=new Padding(5,0,5,0);
        box.Paint+=(_,e)=>{
            if(box.Width<8 || box.Height<16)return;
            using var pen=new Pen(Accent,1.4f);
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,8,box.Width-3,box.Height-10),new Size(7,7));
        };
        box.Resize+=(_,_)=>box.Invalidate();
        var grid=new DataGridView {
            Name="tuneProblemList",Left=18,Top=24,ReadOnly=true,
            AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,
            RowHeadersVisible=false,BackgroundColor=PanelColor,BorderStyle=BorderStyle.None,
            AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells,
            AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            EnableHeadersVisualStyles=false,GridColor=Color.LightGray,
            ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle {BackColor=Color.Silver,ForeColor=Color.Black},
            DefaultCellStyle=new DataGridViewCellStyle {BackColor=Color.WhiteSmoke,ForeColor=Color.Black,
                WrapMode=DataGridViewTriState.True,Padding=new Padding(3),SelectionBackColor=Color.AliceBlue,SelectionForeColor=Color.Black}
        };
        for(int i=0;i<4;i++){
            DataGridViewColumn col=i==3?new DataGridViewButtonColumn {Text=L("tp7"),UseColumnTextForButtonValue=true}:new DataGridViewTextBoxColumn();
            col.HeaderText=L("tp"+(4+i));
            col.SortMode=DataGridViewColumnSortMode.NotSortable;
            col.FillWeight=new float[]{226,391,122,110}[i];
            col.MinimumWidth=new int[]{130,185,76,68}[i];
            grid.Columns.Add(col);
        }
        grid.CellContentClick+=(_,e)=>{
            if(e.RowIndex>=0 && e.ColumnIndex==3)
                if(grid.Rows[e.RowIndex].Tag is HelpTopic topic)OpenDocumentation(topic);
        };
        box.Controls.AddRange([grid,caption]);
        page.Controls.AddRange([box,title]);
        void Fit()=>grid.Size=new Size(FrameworkApi.Clamp(box.ClientSize.Width-32,1,849),Math.Max(1,box.ClientSize.Height-36));
        box.Resize+=(_,_)=>Fit();Fit();
        List<TuneIssue> previous=new();
        showProblem=issues=>{
            if(previous.SequenceEqual(issues))return;
            previous=issues;
            grid.Rows.Clear();
            foreach(var issue in issues){
                int row=grid.Rows.Add(issue.Title,issue.Description,"",L("tp7"));
                grid.Rows[row].Tag=issue.Topic;
            }
            grid.ClearSelection();
            if(hasProblem==(issues.Count!=0))return;
            hasProblem=issues.Count!=0;
            AlignAlert();
            alert.ForeColor=Color.Red;
            alert.Visible=hasProblem;
            blink.Enabled=hasProblem;
        };
        return page;
    }

    internal sealed record TuneIssue(HelpTopic Topic,string Title,string Description);
    internal static List<TuneIssue> CheckTune(bool staged,IDictionary<string,string> outputs,
        string[] analog,string[] pulses,int[] order,bool wasted,string stagedTitle,string stagedText)
    {
        var issues=new List<TuneIssue>();
        if(staged&&!outputs.Any(p=>p.Key.StartsWith("INJ",StringComparison.Ordinal)&&p.Value.StartsWith("Secondary injector ",StringComparison.Ordinal)))
            issues.Add(new(HelpTopic.ProblemSecondary,stagedTitle,stagedText));
        if(!order.OrderBy(n=>n).SequenceEqual(Enumerable.Range(1,order.Length)))
            issues.Add(new(HelpTopic.ProblemOrder,"Invalid engine firing order","Each cylinder must appear exactly once in the firing order."));
        if(wasted&&order.Length==1)
            issues.Add(new(HelpTopic.ProblemSpark,"Wasted spark not supported on 1 cylinder engines","Check the ignition system type in Ignition settings."));
        void CheckInputs(string[] functions,string bank,string title,HelpTopic topic){
            foreach(var group in functions.Select((value,i)=>(value,i)).Where(x=>!string.IsNullOrEmpty(x.value)).GroupBy(x=>x.value).Where(g=>g.Count()>1))
                issues.Add(new(topic,title,group.Key+" is assigned to "+string.Join(", ",group.Select(x=>bank+" "+(x.i+1)))+"."));
        }
        CheckInputs(analog,"AIN","AIN class used on 2 inputs",HelpTopic.ProblemAin);
        CheckInputs(pulses,"Pulse","Pulse function used on 2 inputs",HelpTopic.ProblemPulse);
        foreach(var group in outputs.Where(p=>p.Value is not ("Disabled" or "Injector output" or "Ignition output")).GroupBy(p=>p.Value).Where(g=>g.Count()>4))
            issues.Add(new(HelpTopic.ProblemOutput,"Output function used on more than 4 outputs",group.Key+" is assigned to "+string.Join(", ",group.Select(p=>p.Key))+"."));
        return issues;
    }
}
