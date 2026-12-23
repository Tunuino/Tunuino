using System.Text.RegularExpressions;

namespace Tunuino;

internal sealed partial class StartWindow
{
    private void BuildMathEditor(Panel panel,Dictionary<string,string> labels,Action save,Func<bool> saved){
        var script=new RichTextBox{Name="mcScript",Left=34,Top=31,Width=panel.Width-34,Height=390,
            Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top,DetectUrls=false,AcceptsTab=true,WordWrap=false,
            BorderStyle=BorderStyle.None,ForeColor=Color.WhiteSmoke,BackColor=Color.FromArgb(31,31,31),
            Font=new Font("Consolas",10),Text=labels.GetValueOrDefault("mcDraft",labels.GetValueOrDefault("mcCode",""))};
        var result=Caption("Ready",6,422,panel.Width-12,22);
        result.Name="mcResult";result.Anchor=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
        var gutter=new Panel{Left=0,Top=31,Width=34,Height=390,BackColor=Color.FromArgb(27,27,27)};
        gutter.Paint+=(_,e)=>{
            int first=script.GetLineFromCharIndex(script.GetCharIndexFromPosition(Point.Empty));
            for(int i=first;i<first+32;i++){
                int pos=script.GetFirstCharIndexFromLine(i);
                if(pos<0)break;
                e.Graphics.DrawString((i+1).ToString(),script.Font,Brushes.Gray,1,script.GetPositionFromCharIndex(pos).Y);
            }
        };
        script.VScroll+=(_,_)=>gutter.Invalidate();
        panel.Controls.AddRange([gutter,script,result]);
        Button ActionButton(string name,string title,int x,int width){
            var b=new Button{Name=name,Text=title,UseMnemonic=false,Left=x,Top=2,Height=26,Width=width,FlatStyle=FlatStyle.Flat,
                ForeColor=Color.WhiteSmoke,BackColor=Color.FromArgb(60,60,65)};
            b.FlatAppearance.BorderColor=Color.DimGray;
            panel.Controls.Add(b);return b;
        }
        void Example(string code){
            if(script.TextLength>0&&MessageBox.Show(panel,"Replace the current script?", "Mini Scripts",MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            script.SelectAll();script.SelectedText=code;
        }
        ActionButton("mcSimple","simple example",5,108).Click+=(_,_)=>Example("A * B + C");
        ActionButton("mcLogic","logic example",116,108).Click+=(_,_)=>Example("if A > B then\n    return C\nelse\n    return D\nend");
        var compile=ActionButton("mcCompile","Save & Compile",panel.Width-146,140);
        compile.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        script.TextChanged+=(_,_)=>{
            gutter.Invalidate();labels["mcDraft"]=script.Text;save();
            result.Text="Modified";
        };
        compile.Click+=(_,_)=>{
            try{
                MathScript.Check(script.Text);
                labels["mcCode"]=script.Text;save();
                result.Text=saved()?"Syntax checked locally. ECU compilation unavailable.":"Unable to save.";
            }catch(FormatException ex){result.Text=ex.Message;}
        };
    }

    // Local syntax checks only. No user text is passed to a host language or ECU.
    internal sealed class MathScript
    {
        private static readonly Regex Lex=new(@"\G(?:\s+|--[^\n]*|0[xX][a-fA-F0-9]+|0[bB][01]+|(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?|[a-zA-Z_]\w*|\*\*|<<|>>|==|!=|<=|>=|[-+*/%&|^~<>=(),.])",RegexOptions.CultureInvariant);
        private readonly List<(string word,int line)> tokens=new();
        private readonly HashSet<string> locals=new(StringComparer.OrdinalIgnoreCase);
        private int at;
        private string Word=>tokens[at].word;
        private FormatException Error(string reason)=>new($"Line {tokens[at].line}: {reason}");
        private bool Take(string word){if(Word!=word)return false;at++;return true;}
        private void Need(string word){if(!Take(word))throw Error("Expected "+word);}
        private string Identifier(){
            if(Word.Length==0||!(char.IsLetter(Word[0])||Word[0]=='_'))throw Error("Expected a name");
            return tokens[at++].word;
        }
        internal static void Check(string text){
            var p=new MathScript();
            int line=1;
            if(text.Length>32768)throw new FormatException("Script too long for local validation.");
            for(int i=0;i<text.Length;){
                var m=Lex.Match(text,i);
                if(!m.Success)throw new FormatException($"Line {line}: invalid character");
                if(!char.IsWhiteSpace(m.Value[0])&&!m.Value.StartsWith("--"))p.tokens.Add((m.Value.ToUpperInvariant(),line));
                line+=m.Value.Count(c=>c=='\n');i+=m.Length;
            }
            p.tokens.Add(("",line));
            if(p.Word is "IF" or "RETURN" or "LOCAL" || p.tokens.Any(t=>t.word=="RETURN")){
                if(!p.Block(0))throw p.Error("Expected return");
            }else p.Expr(0,0);
            if(p.Word!="")throw p.Error("Unexpected "+p.Word);
        }
        private bool Block(int depth){
            if(depth>48)throw Error("Too many nested blocks");
            bool returned=false;
            while(Word is not ("" or "END" or "ELSE" or "ELSEIF")){
                if(Take("IF")){
                    do{
                        Expr(0,0);Need("THEN");returned|=Block(depth+1);
                    }while(Take("ELSEIF"));
                    if(Take("ELSE"))returned|=Block(depth+1);
                    Need("END");
                }else if(Take("RETURN")){Expr(0,0);returned=true;}
                else if(Take("LOCAL")){
                    string name=Identifier();
                    if(name is "A" or "B" or "C" or "D" or "E" or "RTDATA" or "IF" or "THEN" or "ELSE" or "ELSEIF" or "END" or "RETURN" or "LOCAL" || locals.Count>=8||locals.Contains(name))throw Error("Invalid local variable");
                    Need("=");Expr(0,0);locals.Add(name);
                }else if(locals.Contains(Word)){at++;Need("=");Expr(0,0);}
                else if(Word is "SET" or "SETTMR")Expr(0,0);
                else throw Error("Unexpected "+Word);
            }
            return returned;
        }
        private void Expr(int minimum,int depth){
            if(depth>64)throw Error("Expression too deep");
            if(Take("(")){Expr(0,depth+1);Need(")");}
            else if(Take("-")||Take("+")||Take("~")||Take("NOT"))Expr(11,depth+1);
            else if(Take("RTDATA")){Need(".");Identifier();}
            else if(Word is "A" or "B" or "C" or "D" or "E"||locals.Contains(Word)||Word.Length>0&&(char.IsDigit(Word[0])||Word.Length>1&&Word[0]=='.'))at++;
            else{
                int count=Word switch{
                    "ABS" or "SIGN" or "SQRT" or "EXP" or "LOG" or "SIN" or "COS" or "TAN" or "FLOOR" or "CEIL" or "ROUND" or "ISNAN" or "GET" or "GETTMR"=>1,
                    "MIN" or "MAX" or "POW" or "SET" or "SETTMR"=>2,
                    "CLAMP" or "LERP"=>3,"MAP"=>5,_=>throw Error("Expected a value or function")
                };
                at++;Need("(");
                for(int i=0;i<count;i++){if(i>0)Need(",");Expr(0,depth+1);}
                Need(")");
            }
            while(true){
                int precedence=Word switch{
                    "OR"=>1,"AND"=>2,"==" or "!=" or ">" or "<" or ">=" or "<="=>3,
                    "|"=>4,"^"=>5,"&"=>6,"<<" or ">>"=>7,"+" or "-"=>8,
                    "*" or "/" or "%"=>9,"**"=>11,_=>-1
                };
                if(precedence<minimum)return;
                at++;Expr(precedence==11?11:precedence+1,depth+1);
            }
        }
    }
}
