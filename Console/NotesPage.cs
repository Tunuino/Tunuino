namespace Tunuino;

internal sealed partial class StartWindow
{
    Action<ProteusUsb.State> notesState = _=>{};
    bool notesBusy;
    private Control NotesPage()
    {
        var page=new Panel { Name="notesPage",Dock=DockStyle.Fill,Visible=false,Padding=new Padding(10,0,14,10) };
        var title=Caption(L("notes"),0,0,440,26);
        title.Dock=DockStyle.Top;
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        var box=new GroupBox { Dock=DockStyle.Fill,Text=L("notes"),ForeColor=Color.WhiteSmoke,
            BackColor=PanelColor,Padding=new Padding(12,10,12,10) };
        box.Paint+=(_,e)=>{
            e.Graphics.Clear(PanelColor);
            using var pen=new Pen(Accent,1.4f);
            int y=box.Font.Height/2;
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,y,box.Width-3,box.Height-y-2),new Size(7,7));
            TextRenderer.DrawText(e.Graphics,box.Text,box.Font,new Point(9,0),box.ForeColor,PanelColor);
        };
        var field=new TextBox { Name="notesText",AccessibleName=L("notes"),Dock=DockStyle.Fill,
            Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,AcceptsReturn=true,
            BackColor=Color.WhiteSmoke,ForeColor=Color.Black,BorderStyle=BorderStyle.FixedSingle };
        var status=Caption(L("notesNeed"),0,0,480,24);
        status.Dock=DockStyle.Bottom;
        box.Controls.Add(field);
        box.Controls.Add(status);
        page.Controls.Add(box);
        page.Controls.Add(title);

        ProteusUsb.Identity? connected=null,owner=null;
        ProteusUsb.Note? saved=null;
        bool closeAfterSave=false;
        bool dirty()=>saved!=null && saved.Text!=field.Text;
        void EnableEditing()
        {
            field.ReadOnly=notesBusy || saved==null || owner!=connected;
        }
        async Task Transfer(bool write)
        {
            if(notesBusy || Flashing || connected==null || !write && !page.Visible) return;
            if(write && (!dirty() || connected!=owner)) return;
            if(!write && dirty()) return;
            var board=connected;
            var edit=write ? new ProteusUsb.Note(saved!.Revision,field.Text) : null;
            notesBusy=true;
            EnableEditing();
            status.Text=L(write?"notesSaving":"notesLoading");
            try
            {
                var response=await Task.Run(()=>Usb.ExchangeNote(board,edit));
                if(IsDisposed || board!=connected && (!write || owner==null)) return;
                owner=board;
                saved=response;
                if(!write) field.Text=response.Text;
                status.Text=L(write?"notesSaved":"notesHint");
            }
            catch(Exception ex)
            {
                if(IsDisposed) return;
                status.Text=L(!write?"notesReadError":ex is ArgumentException?"notesSize":"notesError");
                if(write) MessageBox.Show(this,status.Text,L("notes"),MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
            finally
            {
                notesBusy=false;
                if(!IsDisposed) {
                    EnableEditing();
                    if(closeAfterSave) {
                        closeAfterSave=false;
                        if(!dirty()) BeginInvoke(new Action(Close));
                    }
                    if(connected!=board && !dirty()) {
                        saved=null; owner=null; field.Clear();
                        status.Text=L("notesNeed");
                        if(connected!=null && page.Visible) _=Transfer(false);
                    }
                }
            }
        }
        notesState=state=>{
            var next=state.Info!=null && (state.Info.Features&4)!=0 ? state.Board : null;
            if(state.Access is {Open:false} policy && (policy.Mask&4)!=0) {
                connected=owner=null;
                saved=null;
                field.Clear();
                field.ClearUndo();
                field.ReadOnly=true;
                return;
            }
            if(next==connected) return;
            connected=next;
            if(dirty()) {
                status.Text=L("notesError");
                EnableEditing();
                return;
            }
            if(notesBusy) return;
            owner=null; saved=null;
            field.Clear();
            field.ReadOnly=true;
            status.Text=L("notesNeed");
            if(page.Visible) _=Transfer(false);
        };
        field.TextChanged+=(_,_)=>{ if(!notesBusy) status.Text=L("notesHint"); };
        Deactivate+=async (_,_)=>{ if(field.ContainsFocus) await Transfer(true); };
        field.Leave+=async (_,_)=>await Transfer(true);
        page.VisibleChanged+=(_,_)=>{ if(page.Visible) _=Transfer(false); else _=Transfer(true); };
        FormClosing+=async (_,e)=>{
            if(e.Cancel || !dirty() && !notesBusy) return;
            e.Cancel=true;
            if(notesBusy) { closeAfterSave=true; return; }
            await Transfer(true);
            if(!dirty()) BeginInvoke(new Action(Close));
            else if(MessageBox.Show(this,L("notesDiscard"),L("notes"),MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes) {
                saved=null; BeginInvoke(new Action(Close));
            }
        };
        return page;
    }
}