namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel ErrorCodesPage(out string heading)
    {
        string[] labels=language.Attribute("id")!.Value switch {
            "pt"=>["Códigos de erro","Estado","Descrição","Ajuda","Apagar códigos"],
            "de"=>["Fehlercodes","Status","Beschreibung","Hilfe","Fehler löschen"],
            "fr"=>["Codes défaut","État","Description","Aide","Effacer les codes"],
            _=>["Error codes","State","Description","Help","Reset codes"]
        };
        heading=labels[0];
        var page=new Panel{Name="ecuErrors",Dock=DockStyle.Fill,Visible=false,Padding=new Padding(10,0,12,16)};
        var title=Caption(heading,0,0,500,26);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var box=new Panel{BackColor=PanelColor,Padding=new Padding(18,24,12,12)};
        page.Resize+=(_,_)=>box.SetBounds(10,26,Math.Max(1,page.ClientSize.Width-22),FrameworkApi.Clamp(page.ClientSize.Height-42,100,506));
        box.Paint+=(_,e)=>{
            if(box.Width<8||box.Height<16)return;
            using var pen=new Pen(Accent,1.4f);
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,8,box.Width-3,box.Height-10),new Size(7,7));
        };
        box.Resize+=(_,_)=>box.Invalidate();
        var caption=Caption(heading+" (CEL)",10,0,200,18);
        caption.AutoSize=true;caption.BackColor=PanelColor;caption.Padding=new Padding(5,0,5,0);
        var grid=new DataGridView{
            Name="ecuErrorList",Dock=DockStyle.Fill,ReadOnly=true,RowHeadersVisible=false,
            AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,
            BackgroundColor=PanelColor,BorderStyle=BorderStyle.None,EnableHeadersVisualStyles=false,
            ColumnHeadersHeight=21,ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{
                BackColor=Color.Silver,ForeColor=Color.Black,Font=new Font(Font,FontStyle.Underline)},
            DefaultCellStyle=new DataGridViewCellStyle{ForeColor=Color.Black,BackColor=Color.WhiteSmoke,WrapMode=DataGridViewTriState.True},
            AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells
        };
        int[] widths=[30,120,400,44];
        for(int i=0;i<4;i++){
            DataGridViewColumn column=i==3?new DataGridViewButtonColumn{Text=labels[3],UseColumnTextForButtonValue=true}:new DataGridViewTextBoxColumn();
            column.HeaderText=i==0?"#":labels[i];
            column.Width=widths[i];
            if(i<3)column.SortMode=DataGridViewColumnSortMode.Automatic;
            grid.Columns.Add(column);
        }
        grid.CellContentClick+=(_,e)=>{if(e.RowIndex>=0&&e.ColumnIndex==3)OpenDocumentation(HelpTopic.EcuErrors);};
        var footer=new Panel{Dock=DockStyle.Bottom,Height=30};
        // Proteus currently exposes no CEL read/reset command. Never clear a local copy as a substitute.
        var reset=new Button{Name="resetEcuErrors",Text=labels[4],Enabled=false,FlatStyle=FlatStyle.Flat,
            BackColor=Color.FromArgb(48,48,52),ForeColor=Color.White,Width=Math.Max(110,TextRenderer.MeasureText(labels[4],Font).Width+18),Height=24,Top=6};
        reset.FlatAppearance.BorderColor=Color.DimGray;
        footer.Controls.Add(reset);
        box.Controls.Add(grid);box.Controls.Add(footer);box.Controls.Add(caption);
        page.Controls.Add(box);page.Controls.Add(title);
        return page;
    }
}
