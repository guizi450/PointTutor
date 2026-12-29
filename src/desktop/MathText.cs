using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;

namespace PointTutor {
static class MathText {
    internal class Piece {
        internal string Text;
        internal bool Math,Block,Open;
        public Piece(string text,bool math=false,bool block=false,bool open=false){
            Text=text;Math=math;Block=block;Open=open;
        }
    }
    // Read whole delimiters before dispatching a phrase to TTS, even for split SSE messages.
    static readonly Regex Start=new Regex(@"\\[\(\[]|\$\$|\$(?=\s*[^$\s])|(?<![a-zA-Z0-9_:\\])(?:[A-Za-zα-ωΑ-Ω](?=\^|_(?:[a-zA-Z](?![a-zA-Z])|[0-9{α-ωΑ-Ω\\]))|\\(?:d?frac|tfrac|sqrt|sum|prod|int|mathbf|mathcal|alpha|beta|gamma|delta|theta|rho|sigma|lambda|phi|pi|omega|infty|mu|Delta|Sigma|Omega)(?![a-zA-Z]))",RegexOptions.Compiled);
    static bool IsBareChar(char c)=>c>='Α'&&c<='ω'||"∈≤≥×∑−".IndexOf(c)>=0||c<128&&(char.IsLetterOrDigit(c)||@"\{}()[]_^+-*/=,.!<>| ".IndexOf(c)>=0);
    internal static bool HasMath(string s)=>Start.IsMatch(s)||Regex.IsMatch(s,@"(?:\\|\$)$");
    internal static IEnumerable<Piece> Parts(string text,bool streaming=false){
        int at=0;
        while(at<text.Length){
            var m=Start.Match(text,at);
            if(!m.Success){
                var rest=text.Substring(at);
                if(streaming)rest=Regex.Replace(rest,@"(?:\\[a-zA-Z]*|\$)$","");
                if(rest.Length>0)yield return new Piece(rest);
                break;
            }
            if(m.Index>at)yield return new Piece(text.Substring(at,m.Index-at));
            var token=m.Value;
            var end=token==@"\("?@"\)":token==@"\["?@"\]":token.StartsWith("$")?token:null;
            if(end==null){
                at=m.Index;
                while(at<text.Length&&IsBareChar(text[at])){
                    if(at>m.Index && text[at]=='\\' && at+1<text.Length && "([".Contains(text[at+1].ToString()))break;
                    at++;
                }
                yield return new Piece(text.Substring(m.Index,at-m.Index),true,false,streaming&&at==text.Length);
                continue;
            }
            int begin=m.Index+m.Length;
            int stop=text.IndexOf(end,begin,StringComparison.Ordinal);
            if(stop<0 && token=="$" && !streaming && begin<text.Length && char.IsDigit(text[begin])){
                yield return new Piece("$");at=begin;continue;
            }
            bool open=stop<0;
            yield return new Piece(text.Substring(begin,(open?text.Length:stop)-begin),true,token.Length==2&&token!=@"\(",open);
            if(open)break;
            at=stop+end.Length;
        }
    }
    internal static bool Incomplete(string s){
        if(!Start.IsMatch(s))return false;
        foreach(var p in Parts(s,true))if(p.Open)return true;
        return false;
    }
    internal static string FormulaOnly(string s){
        var math=Parts(s).Where(p=>p.Math&&!p.Open).ToList();
        var equations=math.Where(p=>p.Block||p.Text.Contains("=")).ToList();
        return string.Join(Locale.English?". ":"。", (equations.Count>0?equations:math).Select(p=>FormulaWords(p.Text)).Distinct());
    }
    // Speech follows the raw stream, but keep the paper's displayed equation
    // above its explanation. Only move a single complete block after a lead.
    internal static string DisplayOrder(string text){
        int open=text.IndexOf(@"\[",StringComparison.Ordinal);
        if(open<1||open>90)return text;
        int end=text.IndexOf(@"\]",open+2,StringComparison.Ordinal);
        if(end<0)return text;
        string lead=text.Substring(0,open).Trim();
        if((Locale.English?!(lead.EndsWith(".")&&lead.IndexOf('.')==lead.Length-1):(!lead.EndsWith("。")||lead.IndexOf('。')!=lead.Length-1))||HasMath(lead))return text;
        return text.Substring(open,end+2-open)+"\n"+lead+"\n"+text.Substring(end+2).TrimStart();
    }
    internal static string Narrate(string text){
        var natural=Speak(text,true);
        return string.IsNullOrWhiteSpace(natural)?Speak(text):natural;
    }
    internal static string Speak(string s,bool narrative=false){
        var result=new StringBuilder();
        foreach(var p in Parts(s)){
            if(!p.Math){result.Append(p.Text);continue;}
            if(narrative){
                if(p.Block)continue;
                if(Regex.IsMatch(p.Text,@"^\s*[A-Za-z][_^].*\(.+\)\s*$") && !p.Text.Contains("=")){
                    if(Locale.English)result.Append(" this term ");else if(!Regex.IsMatch(result.ToString(),@"(?:核函数项?|权重|贡献值|函数值)\s*$"))result.Append(Regex.IsMatch(result.ToString(),@"(?:每个|一个|各个)\s*$")?"函数值":"这一项");
                    continue;
                }
                if(Regex.IsMatch(result.ToString(),@"(?:核函数项?|密度|权重|集合|参数|半径|距离|向量|贡献值|系数|贡献|函数值|邻域|面积|体积|概率)\s*$") &&
                    Regex.IsMatch(p.Text,@"^\s*(?:[A-Za-zα-ωΑ-Ω]|\\[a-zA-Z]+)(?:[_^][\\{}a-zA-Zα-ωΑ-Ω0-9_^]+)?\s*$"))continue;
            }
            var words=FormulaWords(p.Text);
            if(!Locale.English && narrative && words.Contains("属于 花体 ") && !words.Contains("求和"))words=words.Replace("属于 花体 ","属于集合 ");
            if(words.Length>0)result.Append(" ").Append(words).Append(" ");
        }
        string spoken=Regex.Replace(result.ToString(),@"[＊*#_"+"\u0060"+@"~]","").Trim();
        spoken=Regex.Replace(spoken,@"[α-ωΑ-Ω]",m=>FormulaWords(m.Value));
        spoken=Regex.Replace(spoken,@"(?<=[0-9])\s*([+=×÷])\s*(?=[0-9])",m=>FormulaWords(m.Groups[1].Value));
        return Regex.Replace(Regex.Replace(spoken,@"[ \t]+"," "),@"[ ，]+(?=[，。！？；])","");
    }
    internal static string FormulaWords(string text){
        if(text.Length>1600)return Locale.English?"this longer expression":"这段较长的算式";
        var parser=new Reader(text);
        string result=parser.Read('\0',0);
        result=Regex.Replace(result,@"[\\{}_^$]"," ");
        return Regex.Replace(result,@"\s+"," ").Trim();
    }
    // Consume a TeX atom (a symbol, a command, or a braced group). No macro expansion.
    class Reader {
        readonly string s; int i;
        internal Reader(string text){s=text;}
        static readonly Dictionary<string,string> words=new Dictionary<string,string>{
            {"alpha","阿尔法"},{"beta","贝塔"},{"gamma","伽马"},{"delta","德尔塔"},{"epsilon","艾普西隆"},{"varepsilon","艾普西隆"},
            {"zeta","泽塔"},{"eta","伊塔"},{"theta","西塔"},{"vartheta","西塔"},{"iota","约塔"},{"kappa","卡帕"},{"lambda","拉姆达"},
            {"mu","缪"},{"nu","纽"},{"xi","克西"},{"pi","派"},{"rho","柔"},{"varrho","柔"},{"sigma","西格玛"},{"tau","陶"},
            {"upsilon","宇普西隆"},{"phi","斐"},{"varphi","斐"},{"chi","凯"},{"psi","普赛"},{"omega","欧米伽"},
            {"in","属于"},{"notin","不属于"},{"subset","包含于"},{"subseteq","包含于或等于"},{"forall","对于任意"},{"exists","存在"},
            {"infty","无穷大"},{"approx","约等于"},{"equiv","恒等于"},{"ne","不等于"},{"neq","不等于"},{"ge","大于等于"},{"geq","大于等于"},
            {"le","小于等于"},{"leq","小于等于"},{"lt","小于"},{"gt","大于"},{"pm","加减"},{"times","乘以"},{"cdot","乘以"},{"div","除以"},
            {"partial","偏微分"},{"nabla","纳布拉"},{"to","趋于"},{"rightarrow","指向"},{"Rightarrow","推出"},{"propto","正比于"},
            {"sin","正弦"},{"cos","余弦"},{"tan","正切"},{"log","对数"},{"ln","自然对数"},{"exp","指数函数"},{"lim","极限"},
            {"max","最大值"},{"min","最小值"},{"cup","并集"},{"cap","交集"},{"lVert","范数"},{"rVert",""},{"Vert","范数"},
            {"left",""},{"right",""},{"displaystyle",""},{"textstyle",""},{"limits",""},{"nolimits",""},{"quad"," "},{"qquad"," "},
            {"mathbf",""},{"mathrm",""},{"mathsf",""},{"boldsymbol",""},{"text",""},{"operatorname",""},{"mathit",""},{"mathbb","双线体"},
            {"mathcal","花体"},{"vec","向量"},{"hat","带帽"},{"bar","上横线"},{"overline","上横线"},{"cdots","等等"},{"ldots","等等"}
        };
        static readonly Dictionary<string,string> EnglishWords=new Dictionary<string,string>{
            {"varepsilon","epsilon"},{"vartheta","theta"},{"varrho","rho"},{"varphi","phi"},
            {"in","in"},{"notin","not in"},{"subset","subset of"},{"subseteq","subset or equal"},{"forall","for every"},{"exists","there exists"},
            {"infty","infinity"},{"approx","approximately equals"},{"equiv","identically equals"},{"ne","not equal"},{"neq","not equal"},
            {"ge","greater than or equal to"},{"geq","greater than or equal to"},{"le","less than or equal to"},{"leq","less than or equal to"},
            {"lt","less than"},{"gt","greater than"},{"pm","plus or minus"},{"times","times"},{"cdot","times"},{"div","divided by"},
            {"partial","partial derivative"},{"nabla","nabla"},{"to","approaches"},{"rightarrow","points to"},{"Rightarrow","implies"},{"propto","proportional to"},
            {"sin","sine"},{"cos","cosine"},{"tan","tangent"},{"log","logarithm"},{"ln","natural log"},{"exp","exponential"},{"lim","limit"},{"max","maximum"},{"min","minimum"},
            {"cup","union"},{"cap","intersection"},{"lVert","norm"},{"Vert","norm"},{"mathbb","blackboard bold"},{"mathcal","calligraphic"},{"vec","vector"},{"hat","hat"},{"bar","bar"},{"overline","bar"},{"cdots","and so on"},{"ldots","and so on"}
        };
        static string Word(string name){
            if(Locale.English){
                if(EnglishWords.TryGetValue(name,out var e))return e;
                if(words.TryGetValue(name,out var original))return original.Trim().Length==0?"":name;
                if(words.ContainsKey(name.ToLowerInvariant()))return "capital "+name.ToLowerInvariant();
                return "symbol";
            }
            if(words.TryGetValue(name,out string t))return t;
            if(words.TryGetValue(name.ToLowerInvariant(),out t))return "大写"+t;
            return "该符号";
        }
        void Space(){while(i<s.Length&&char.IsWhiteSpace(s[i]))i++;}
        string Atom(int depth){
            Space();if(i>=s.Length)return "";
            if(depth>36){i=s.Length;return Locale.English?"complex expression":"复杂表达式";}
            char c=s[i++];
            if(c=='{')return Read('}',depth+1);
            if(c=='(')return "，括号内 "+Read(')',depth+1);
            if(c=='\\'){
                int start=i;
                while(i<s.Length && IsLetter(s[i]))i++;
                if(start==i){if(i<s.Length)i++;return " ";}
                string cmd=s.Substring(start,i-start);
                if(cmd=="frac"||cmd=="tfrac"||cmd=="dfrac"){
                    var top=Atom(depth+1);var bottom=Atom(depth+1);
                    if(Locale.English)return top+" over "+bottom;
                    if(top.Length<=3&&bottom.Length<=3)return bottom+"分之"+top;
                    return "分子是 "+top+"，分母是 "+bottom+"，";
                }
                if(cmd=="sqrt"){
                    Space();
                    if(i<s.Length&&s[i]=='['){i++;var degree=Read(']',depth+1);var radicand=Atom(depth+1);return Locale.English?degree+" root of "+radicand:radicand+" 的 "+degree+" 次方根";}
                    return (Locale.English?"square root of ":"根号下 ")+Atom(depth+1);
                }
                if(cmd=="sum"||cmd=="prod"||cmd=="int"){
                    string lower="",upper="";
                    Space();
                    if(s.IndexOf(@"\limits",i,StringComparison.Ordinal)==i)i+=7;
                    Space();
                    while(i<s.Length && (s[i]=='_'||s[i]=='^')){
                        if(s[i++]=='_')lower=Atom(depth+1);else upper=Atom(depth+1);
                        Space();
                    }
                    string op=cmd=="sum"?"求和":cmd=="prod"?"连乘":"积分";
                    if(Locale.English){var eop=cmd=="sum"?"sum":cmd=="prod"?"product":"integral";return eop+(lower!=""?" from "+lower:"")+(upper!=""?" to "+upper:"")+" of ";}
                    if(upper!="")return "从 "+lower+" 到 "+upper+"，"+op+"，";
                    if(lower.Contains(" 属于 ")){
                        var pair=lower.Split(new[]{" 属于 "},StringSplitOptions.None);
                        return "对集合 "+pair[1]+" 中的每个 "+pair[0]+" "+op+"，";
                    }
                    if(lower!="")return "对所有满足 "+lower+" 的项"+op+"，";
                    return op+"，";
                }
                return Word(cmd);
            }
            if(c=='_')return (Locale.English?"subscript ":"下标 ")+Atom(depth+1);
            if(c=='^'){
                var exponent=Atom(depth+1);
                return Locale.English?(exponent=="2"?"squared":exponent=="3"?"cubed":"to the power of "+exponent):(exponent=="2"?"的平方":exponent=="3"?"的立方":"上标 "+exponent);
            }
            if(IsLetter(c))return (char.IsUpper(c)&&s.Contains(char.ToLowerInvariant(c).ToString())?(Locale.English?"capital ":"大写 "):"")+char.ToUpperInvariant(c);
            if(char.IsDigit(c)){
                int start=i-1;
                while(i<s.Length&&char.IsDigit(s[i]))i++;
                return s.Substring(start,i-start);
            }
            switch(c){
                case '=':return Locale.English?"equals":"等于";case '+':return Locale.English?"plus":"加";case '-':case '−':return Locale.English?"minus":"减";
                case '*':case '×':case '·':return Locale.English?"times":"乘以";case '/':case '÷':return Locale.English?"divided by":"除以";
                case '<':return Locale.English?"less than":"小于";case '>':return Locale.English?"greater than":"大于";case '≤':return Locale.English?"less than or equal to":"小于等于";case '≥':return Locale.English?"greater than or equal to":"大于等于";
                case '∑':return Locale.English?"sum":"求和";case '∈':return Locale.English?"in":"属于";case '√':return Locale.English?"square root of":"根号下";
                case '‖':case '|':return Locale.English?"norm":"范数";case '$':case '}':case '~':return "";
                default:
                    const string greek="αβγδεζηθικλμνξοπρστυφχψω";
                    int k=greek.IndexOf(char.ToLowerInvariant(c));
                    if(k>=0&&Locale.English)return "alpha beta gamma delta epsilon zeta eta theta iota kappa lambda mu nu xi omicron pi rho sigma tau upsilon phi chi psi omega".Split(' ')[k];
                    if(k>=0)return "阿尔法 贝塔 伽马 德尔塔 艾普西隆 泽塔 伊塔 西塔 约塔 卡帕 拉姆达 缪 纽 克西 奥密克戎 派 柔 西格玛 陶 宇普西隆 斐 凯 普赛 欧米伽".Split(' ')[k];
                    return c.ToString();
            }
        }
        static bool IsLetter(char c)=>c>='a'&&c<='z'||c>='A'&&c<='Z';
        internal string Read(char end,int depth){
            var b=new StringBuilder();
            while(i<s.Length){
                Space();if(i>=s.Length)break;
                if(s[i]==end){i++;break;}
                var next=Atom(depth);
                if(next.Length>0)b.Append(next).Append(' ');
            }
            return b.ToString().Trim();
        }
    }
}
}
