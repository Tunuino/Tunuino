namespace Tunuino;

internal sealed partial class StartWindow
{
    Preferences prefs;
    readonly string? preferenceFile;
    event Action? PreferencesChanged;
    void ApplyPreferences()
    {
        Usb.PollInterval=prefs["pollSpeed"]=="slowPoll"?5000:2500;
        PreferencesChanged?.Invoke();
    }
    internal void SettingsWarning(string key)=>Shown+=(_,_)=>MessageBox.Show(this,L(key),L("appSettings"));

    Control SettingsPage()
    {
        var page=new Panel { Name="settingsPage",Dock=DockStyle.Fill,Visible=false };
        var title=Caption(L("appSettings"),0,0,500,26);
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
        var general=Section("appSettings",6);
        var units=Section("displayUnits",6);
        var files=Section("prefsFiles",2);
        var tips=new ToolTip();
        page.Disposed+=(_,_)=>tips.Dispose();
        var fields=new Dictionary<string,ComboBox>();
        bool loading=false;
        void Sync()
        {
            loading=true;
            try {
                foreach(var (key,field) in fields) field.SelectedIndex=Array.IndexOf(Preferences.Choices[key],prefs[key]);
            } finally { loading=false; }
        }
        bool Commit(Preferences next)
        {
            if(next["powerMode"]=="enabled" && prefs["powerMode"]!="enabled" &&
                MessageBox.Show(this,L("planConfirm"),L("appSettings"),MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return false;
            try { if(preferenceFile!=null) next.Save(preferenceFile); }
            catch(Exception) { MessageBox.Show(this,L("prefsError")); return false; }
            prefs=next;
            ApplyPreferences();
            return true;
        }
        int index=0;
        foreach(var (key,choices) in Preferences.Choices)
        {
            int y=22+26*(index%6);
            var box=index++<6?general:units;
            var caption=Caption(L(key),13,y,315,23);
            var field=Selector();
            field.Name=key;
            field.AccessibleName=L(key);
            field.Bounds=new Rectangle(335,y,207,23);
            field.Enabled=choices.Length>1;
            foreach(string choice in choices)
                field.Items.Add(choice.All(char.IsLetter) ? (language.Attribute(choice)?.Value??choice) : choice);
            string hint=key switch { "wifiScan"=>"wifiHint","starterKey"=>"starterHint","powerMode"=>"planConfirm",_=>key };
            tips.SetToolTip(caption,L(hint));
            tips.SetToolTip(field,L(hint));
            fields.Add(key,field);
            box.Controls.AddRange([caption,field]);
            field.SelectedIndexChanged+=(_,_)=>{
                if(loading || field.SelectedIndex<0) return;
                var next=new Preferences();
                foreach(string k in fields.Keys) next[k]=prefs[k];
                next[key]=choices[field.SelectedIndex];
                if(!Commit(next)) Sync();
            };
        }
        Sync();
        Button FileButton(string key,int top)
        {
            var b=new Button { Name=key,Text=L(key),Bounds=new Rectangle(14,top,400,24),
                BackColor=Color.FromArgb(51,51,55),FlatStyle=FlatStyle.Flat };
            b.FlatAppearance.BorderColor=Color.DimGray;
            files.Controls.Add(b);
            return b;
        }
        const string filter="Tunuino XML (*.xml)|*.xml";
        FileButton("exportPrefs",22).Click+=(_,_)=>{
            using var dialog=new SaveFileDialog { Filter=filter,FileName="Tunuino-settings.xml",DefaultExt="xml" };
            if(dialog.ShowDialog(this)!=DialogResult.OK) return;
            try { prefs.Save(dialog.FileName); }
            catch(Exception) { MessageBox.Show(this,L("prefsError")); }
        };
        FileButton("importPrefs",48).Click+=(_,_)=>{
            using var dialog=new OpenFileDialog { Filter=filter };
            if(dialog.ShowDialog(this)!=DialogResult.OK) return;
            try { if(Commit(Preferences.Load(dialog.FileName))) Sync(); }
            catch(Exception) { MessageBox.Show(this,L("prefsError")); }
        };
        return page;
    }
}