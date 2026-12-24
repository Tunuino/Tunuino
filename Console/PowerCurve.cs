namespace Tunuino;

internal sealed partial class StartWindow
{
    // Scale the offline reference profile to elapsed time and trap speed.
    // The original generator's internal formula is not documented.
    internal static decimal PowerSample(decimal t, decimal start, decimal et, decimal trap, decimal[] times, decimal[] profile)
    {
        if(t<=0)return start;
        if(t>=et)return trap;
        int end=Array.IndexOf(profile,profile.Max());
        decimal sample=t*times[end]/et;
        int i=1;
        while(i<end&&times[i]<sample)i++;
        decimal fraction=(sample-times[i-1])/(times[i]-times[i-1]);
        decimal v=profile[i-1]+fraction*(profile[i]-profile[i-1]);
        return FrameworkApi.Clamp(v*trap/profile[end],start,trap);
    }

    private void PowerCurveDialog(Panel page,bool wheels,decimal[] times,decimal[] profile)
    {
        using var dialog=new Form{Text="Create base curve",ClientSize=new Size(314,225),StartPosition=FormStartPosition.CenterParent,
            FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,BackColor=page.BackColor,ForeColor=Color.White};
        NumericUpDown Entry(string label,int top,decimal max,int digits){
            var field=new NumericUpDown{Left=15,Top=top+20,Width=105,Maximum=max,DecimalPlaces=digits};
            dialog.Controls.Add(new Label{Left=15,Top=top,Text=label,AutoSize=true});
            dialog.Controls.Add(field);return field;
        }
        var launch=Entry("Launch speed:",10,wheels?1000:30000,wheels?1:0);
        var elapsed=Entry("ET:",62,2500,3);
        var trap=Entry("Trap speed:",114,launch.Maximum,launch.DecimalPlaces);
        dialog.Controls.Add(new Label{Left=130,Top=30,Width=174,Height=54,Text="(Allowed tire slip during launch to not bog down)"});
        var cancel=new Button{Text="Cancel",Left=141,Top=183,Height=30,BackColor=Color.Firebrick,DialogResult=DialogResult.Cancel};
        var ok=new Button{Text="OK",Left=224,Top=183,Height=30,BackColor=Color.Green};
        dialog.Controls.AddRange([cancel,ok]);dialog.AcceptButton=ok;dialog.CancelButton=cancel;
        dialog.Shown+=(_,_)=>elapsed.Focus();
        string key=wheels?"pmTarget":"pmRpm";
        NumericUpDown Field(string name)=>(NumericUpDown)page.Controls.Find(key+name,true).Single();
        ok.Click+=(_,_)=>{
            if(elapsed.Value<=0){elapsed.Focus();return;}
            if(trap.Value<=launch.Value){trap.Focus();return;}
            var axis=Enumerable.Range(0,times.Length).Select(i=>Field("X"+i).Value).ToArray();
            if(axis.Zip(axis.Skip(1)).Any(p=>p.First>=p.Second)){System.Media.SystemSounds.Beep.Play();return;}
            int offset=wheels?3*times.Length:0;
            var cells=Enumerable.Range(0,times.Length).Select(i=>Field("Value"+(i+offset))).ToArray();
            for(int i=0;i<cells.Length;i++){
                var cell=cells[i];
                if(cell.Enabled&&!cell.ReadOnly)
                    cell.Value=Math.Round(PowerSample(axis[i],launch.Value,elapsed.Value,trap.Value,times,profile),cell.DecimalPlaces);
            }
            dialog.DialogResult=DialogResult.OK;
        };
        dialog.ShowDialog(this);
    }
}
