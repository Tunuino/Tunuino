using static Tunuino.ProteusUsb;

namespace Tunuino;

internal sealed partial class StartWindow
{
    Action<State> lockState=_=>{};
    bool changingLock;

    Control LockPage(TreeView tree,TreeNode node,params TreeNode[] pages)
    {
        var page=new Panel { Name="ecuLockPage",Dock=DockStyle.Fill,Visible=false };
        var title=Caption(L("ecuLock"),0,0,500,26);
        title.Dock=DockStyle.Top;
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        var scroll=new Panel { Dock=DockStyle.Fill,AutoScroll=true };
        page.Controls.Add(scroll);
        page.Controls.Add(title);
        var stack=new TableLayoutPanel { Dock=DockStyle.Top,ColumnCount=1,AutoSize=true,
            MinimumSize=new Size(590,0),Padding=new Padding(10,0,14,10) };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        scroll.Controls.Add(stack);
        Panel Section(string key,int rows)
        {
            var box=new Panel { Dock=DockStyle.Top,Height=31+26*rows,BackColor=PanelColor,Margin=new Padding(0,0,0,5) };
            var caption=Caption(L(key),10,0,380,18);
            caption.AutoSize=true;
            caption.Padding=new Padding(5,0,6,0);
            box.Controls.Add(caption);
            box.Paint+=(_,e)=>{
                using var pen=new Pen(Accent,1.4f);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,8,box.Width-3,box.Height-10),new Size(7,7));
            };
            box.Resize+=(_,_)=>box.Invalidate();
            stack.Controls.Add(box);
            return box;
        }

        var group=Section("ecuLock",5);
        var status=Caption("",14,24,545,24);
        var contact=Caption("",14,48,545,24);
        var hint=Caption(L("pwScope"),14,108,540,42);
        Button ActionButton(string key,int x) => new Button {
            Name=key,Text=L(key),Bounds=new Rectangle(x,76,176,29),
            FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(60,60,64),ForeColor=Color.WhiteSmoke
        };
        var setup=ActionButton("pwNew",14);
        var remove=ActionButton("pwDelete",199);
        var login=ActionButton("pwUnlock",14);
        group.Controls.AddRange([status,contact,hint,setup,remove,login]);
        var titles=pages.Select(p=>p.Text).ToArray();
        State current=new("offlineUsb");
        bool Locked(int i)=>i>=0 && current.Access is {Active:true} p && (p.Mask&(1<<i))!=0;
        lockState=s=>{
            current=s;
            var p=s.Access;
            bool active=p?.Active==true;
            status.Text=p==null?L("pwNeed"):active?L("pwSet")+"   •   "+p!.Name:L("pwNo");
            contact.Text=p?.Contact??"";
            setup.Visible=!active || p!.Open;
            setup.Enabled=p!=null && !changingLock && !Flashing;
            remove.Visible=active && p!.Open;
            login.Visible=active && !p!.Open;
            remove.Enabled=login.Enabled=setup.Enabled;
            for(int i=0;i<pages.Length;i++) {
                string label=(Locked(i)?"[L] ":"")+titles[i];
                if(pages[i].Text!=label) pages[i].Text=label;
                if(tree.SelectedNode==pages[i] && Locked(i) && !p!.Open) tree.SelectedNode=node;
            }
        };
        lockState(current);
        async Task<bool> Change(LockChange change,byte mask=0)
        {
            if(changingLock || Flashing || notesBusy || current.Access==null) return false;
            var expected=current;
            string password="",name="",address="";
            changingLock=true;
            lockState(current);
            try {
                if(change==LockChange.Remove && MessageBox.Show(this,L("pwRemove"),L("ecuLock"),
                    MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return false;
                if(change is LockChange.Set or LockChange.Authenticate) {
                    bool create=change==LockChange.Set;
                    using var dialog=new Form { Text=L("ecuLock"),Font=Font,BackColor=PanelColor,
                        ForeColor=Color.WhiteSmoke,FormBorderStyle=FormBorderStyle.FixedDialog,
                        MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,StartPosition=FormStartPosition.CenterParent,
                        ClientSize=new Size(504,create?202:162) };
                    TextBox Input(string key,int y,bool secret=false) {
                        var field=new TextBox {Bounds=new Rectangle(190,y,295,26),UseSystemPasswordChar=secret};
                        dialog.Controls.Add(Caption(L(key),14,y,170,24));
                        dialog.Controls.Add(field);
                        return field;
                    }
                    var tuner=Input("pwName",14);
                    var info=Input("pwContact",46);
                    tuner.Text=expected.Access.Name;
                    info.Text=expected.Access.Contact;
                    tuner.ReadOnly=info.ReadOnly=!create;
                    var first=Input("pwLabel",78,true);
                    var repeat=Input("pwRepeat",110,true);
                    repeat.Visible=dialog.Controls[dialog.Controls.Count-2].Visible=create;
                    var ok=ActionButton(create?"pwSave":"pwOpen",309);
                    ok.Top=create?156:119;
                    dialog.Controls.Add(ok);
                    dialog.AcceptButton=ok;
                    dialog.Shown+=(_,_)=>{ if(!create) first.Focus(); };
                    ok.Click+=(_,_)=>{
                        if(create && (string.IsNullOrWhiteSpace(tuner.Text) || string.IsNullOrWhiteSpace(info.Text)
                            || System.Text.Encoding.UTF8.GetByteCount(tuner.Text)>63 || System.Text.Encoding.UTF8.GetByteCount(info.Text)>127
                            || string.IsNullOrWhiteSpace(first.Text) || first.Text!=repeat.Text)) {
                            MessageBox.Show(dialog,L("pwInvalid"),L("ecuLock")); return;
                        }
                        dialog.DialogResult=DialogResult.OK;
                    };
                    if(dialog.ShowDialog(this)!=DialogResult.OK) return false;
                    password=first.Text; name=tuner.Text; address=info.Text;
                    first.Clear(); repeat.Clear();
                }
                var result=await Task.Run(()=>Usb.ChangeLock(expected,change,password,name,address,mask));
                if(IsDisposed || current.Board!=expected.Board) return false;
                DisplayUsb(result);
                return true;
            } catch(Exception) {
                if(!IsDisposed) MessageBox.Show(this,L("pwError"),L("ecuLock"),MessageBoxButtons.OK,MessageBoxIcon.Warning);
                return false;
            } finally {
                password="";
                changingLock=false;
                if(!IsDisposed) lockState(current);
            }
        }
        setup.Click+=async (_,_)=>await Change(LockChange.Set);
        remove.Click+=async (_,_)=>await Change(LockChange.Remove);
        login.Click+=async (_,_)=>await Change(LockChange.Authenticate);
        tree.BeforeSelect+=(_,e)=>{
            if(e.Node is not TreeNode target || !Locked(Array.IndexOf(pages,target)) || current.Access!.Open) return;
            e.Cancel=true;
            if(!changingLock) BeginInvoke(new Action(async ()=>{
                if(await Change(LockChange.Authenticate)) tree.SelectedNode=target;
            }));
        };
        tree.NodeMouseClick+=(_,e)=>{
            int i=Array.IndexOf(pages,e.Node);
            if(i<0 || e.Button!=MouseButtons.Right || current.Access is not {Active:true} policy) return;
            var board=current.Board;
            var menu=new ContextMenuStrip();
            menu.Items.Add(L(Locked(i)?"pwOpen":"pwLock"),null,async (_,_)=>{
                if(current.Board!=board || current.Access?.Revision!=policy.Revision) return;
                if(!current.Access.Open && !await Change(LockChange.Authenticate)) return;
                if(current.Board==board && current.Access?.Revision==policy.Revision)
                    await Change(LockChange.Mask,(byte)(policy.Mask^(1<<i)));
            });
            menu.Closed+=(_,_)=>BeginInvoke(new Action(menu.Dispose));
            menu.Show(tree,e.Location);
        };
        FormClosing+=(_,e)=>{ if(changingLock) e.Cancel=true; };
        return page;
    }
}