namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel TuneProblemsPage(Panel header,Label connection,Label brand,Action navigate,out Action<bool> showProblem)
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
            connection.Width=!hasProblem?210:Math.Clamp(width-connection.Left-desired,110,210);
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
            Name="tuneProblemList",Dock=DockStyle.Fill,ReadOnly=true,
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
            col.FillWeight=new float[]{27,47,14,12}[i];
            col.MinimumWidth=new int[]{130,185,76,68}[i];
            grid.Columns.Add(col);
        }
        grid.CellContentClick+=(_,e)=>{
            if(e.RowIndex>=0 && e.ColumnIndex==3)
                MessageBox.Show(this,L("tp10"),L("tp8"),MessageBoxButtons.OK,MessageBoxIcon.Information);
        };
        box.Controls.AddRange([grid,caption]);
        page.Controls.AddRange([box,title]);
        showProblem=active=>{
            blink.Stop();
            hasProblem=active;
            AlignAlert();
            alert.ForeColor=Color.Red;
            alert.Visible=active;
            grid.Rows.Clear();
            if(active){
                grid.Rows.Add(L("tp8"),L("tp9")," ",L("tp7"));
                grid.ClearSelection();
                blink.Start();
            }
        };
        return page;
    }
}
