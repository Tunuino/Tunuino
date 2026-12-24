using System.Runtime.InteropServices;

namespace Tunuino;

internal sealed partial class StartWindow
{
    // Detached pages must stay outside the active control tree (Find, validation, help).
    sealed class RecentEditors : IDisposable
    {
        [DllImport("user32.dll")]
        static extern uint GetGuiResources(IntPtr process, uint flags);
        readonly List<(Panel host,int index,Control editor)> recent=new();
        bool closed;
        internal int Hits {get; private set;}
        internal static uint Objects(uint kind)=>GetGuiResources(new IntPtr(-1),kind);
        internal void Forget(Panel host,int index){
            int pos=recent.FindIndex(x=>x.host==host && x.index==index);
            if(pos<0)return;
            var old=recent[pos].editor;
            recent.RemoveAt(pos);
            old.Dispose();
        }
        internal void Trim(){
            if(recent.Count==0)return;
            uint users=Objects(1),gdi=Objects(0);
            while(recent.Count>0 && (recent.Count>10 || users>=8000 || gdi>=8000)){
                var old=recent[0];
                recent.RemoveAt(0);
                old.editor.Dispose();
                if(users>=8000 || gdi>=8000){users=Objects(1);gdi=Objects(0);}
            }
        }
        internal void Park(Panel host,int index=0){
            if(closed || host.Disposing || host.Controls.Count==0)return;
            var child=host.Controls[0];
            child.Visible=false;
            host.Controls.Remove(child);
            recent.Add((host,index,child));
            Trim();
        }
        internal bool Restore(Panel host,int index=0){
            int pos=recent.FindIndex(x=>x.host==host && x.index==index);
            if(pos<0)return false;
            var child=recent[pos].editor;
            recent.RemoveAt(pos);
            if(child.IsDisposed)return false;
            host.Controls.Add(child);
            child.Visible=true;
            Hits++;
            return true;
        }
        public void Dispose(){
            closed=true;
            foreach(var entry in recent)entry.editor.Dispose();
            recent.Clear();
        }
    }
    readonly RecentEditors recentEditors=new();
    internal int NavigationHits=>recentEditors.Hits+tableHits;
}
