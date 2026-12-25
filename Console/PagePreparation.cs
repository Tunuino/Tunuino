namespace Tunuino;

internal sealed partial class StartWindow
{
    Action<int>? preparePages;
    internal void PreparePages(int milliseconds)=>preparePages?.Invoke(milliseconds);
    internal Action ContinuePreparation=()=>{};
    internal int PreparedHandles {get;private set;}
    internal uint UserObjects=>RecentEditors.Objects(1);

    // Stay on the UI thread. Never select a node or run a page factory to predict navigation.
    sealed class PagePreparation : IDisposable
    {
        readonly Panel viewport;
        readonly Dictionary<TreeNode,Control> routes;
        readonly Stack<TreeNode> pending=new();
        readonly Stack<TreeNode> priority=new();
        readonly Stack<Control> work=new();
        readonly HashSet<TreeNode> ready=new();
        readonly System.Windows.Forms.Timer timer=new(){Interval=16};
        TreeNode? current;

        internal PagePreparation(Panel viewport,Dictionary<TreeNode,Control> routes,params TreeNode[] initial){
            this.viewport=viewport;this.routes=routes;
            // Prepare already-mounted pages only. Explicit favourites come first.
            foreach(var pair in routes.Reverse())
                if(pair.Value.HasChildren&&!initial.Contains(pair.Key))pending.Push(pair.Key);
            for(int i=initial.Length-1;i>=0;i--)pending.Push(initial[i]);
            timer.Tick+=(_,_)=>Run(2);
            Application.Idle+=OnIdle;
        }

        // A short slice after dispatching messages also works on systems where
        // the timer has not ticked yet. Never pump nested events during a switch.
        bool busy;
        void OnIdle(object? sender,EventArgs args){
            if(timer.Enabled&&!busy&&priority.Count!=0)Run(2);
        }

        internal void Continue(){
            if(!viewport.IsDisposed&&(pending.Count!=0||work.Count!=0))timer.Start();
        }
        internal void Prioritize(TreeNode? node){
            if(node==null||viewport.IsDisposed)return;
            if(current==node||ready.Contains(node))return;
            if(routes.TryGetValue(node,out var target)&&(!target.HasChildren||target.Visible||target.IsDisposed))return;
            priority.Clear();
            if(routes.ContainsKey(node))priority.Push(node);
            else foreach(TreeNode child in node.Nodes.Cast<TreeNode>().Reverse())
                if(routes.ContainsKey(child))priority.Push(child);
            if(priority.Count==0)return;
            // Keep completed native handles, but don't let a long hidden subtree
            // block the next requested page or hold references to detached controls.
            if(current!=null&&priority.Peek()!=current){
                if(!ready.Contains(current)&&!pending.Contains(current))pending.Push(current);
                work.Clear();
                current=null;
            }
            timer.Start();
        }

        internal void Run(int milliseconds){
            if(busy)return;
            busy=true;
            try{PrepareBatch(milliseconds);}
            finally{busy=false;}
        }
        void PrepareBatch(int milliseconds){
            if(viewport.IsDisposed||!viewport.Visible||!viewport.IsHandleCreated){timer.Stop();return;}
            var clock=System.Diagnostics.Stopwatch.StartNew();
            int batch=0;
            while(clock.ElapsedMilliseconds<milliseconds){
                if(batch++%12==0&&(RecentEditors.Objects(1)>=5400||RecentEditors.Objects(0)>=5400)){
                    timer.Stop();priority.Clear();pending.Clear();work.Clear();current=null;return;
                }
                if(work.Count==0){
                    if(current!=null)ready.Add(current);
                    current=null;
                    if(priority.Count==0&&pending.Count==0){timer.Stop();return;}
                    var node=priority.Count>0?priority.Pop():pending.Pop();
                    if(ready.Contains(node)||node.TreeView==null)continue;
                    var root=routes[node];
                    if(root.Name=="outputConfigPage"||root.IsDisposed||root.Visible||root.Parent!=viewport||!root.HasChildren)continue;
                    current=node;
                    if(root.Dock==DockStyle.Fill)root.Bounds=viewport.ClientRectangle;
                    work.Push(root);
                    continue;
                }
                if(current!=null&&(routes[current].Visible||routes[current].IsDisposed)){
                    work.Clear();
                    continue;
                }
                var item=work.Pop();
                if(item.IsDisposed||item.Disposing||item.Visible||current==null||!routes[current].Contains(item)&&item!=routes[current]||item is MatrixNumber {Column:not null})continue;
                if(!item.IsHandleCreated){
                    _=item.Handle;
                    if(viewport.FindForm() is StartWindow start)start.PreparedHandles++;
                }
                if(item is NumericUpDown || item is SourceGrid.GridVirtual || !item.HasChildren)continue;
                for(int i=item.Controls.Count-1;i>=0;i--)work.Push(item.Controls[i]);
            }
        }
        public void Dispose(){Application.Idle-=OnIdle;timer.Dispose();}
    }
}
