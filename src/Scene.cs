using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace WpMotor
{
    public class Param
    {
        public string Name, Label, Kind; // slider, color, select, toggle
        public float Min, Max = 1;
        public float[] Def;
        public string[] Options;
    }

    public class PassDef
    {
        public string Name = "image";
        public float Scale = 1;
        public int FixedW, FixedH;
        public bool F32;
        public int Count;
        public StringBuilder Code = new StringBuilder();
        public int Line = 1;

        /// <summary>#pass satırındaki tek bir ayar. Aralık dışındaki değer de geçersiz sayılır; alanlar yarım kalmaz.</summary>
        public void Option(string text)
        {
            string[] kv = text.Split('=');
            if (kv.Length < 2) return;
            string v = kv[1];
            if (kv[0] == "scale")
            {
                float s = float.Parse(v, CultureInfo.InvariantCulture);
                if (!(s >= .01f && s <= 4)) throw new FormatException();
                Scale = s;
            }
            else if (kv[0] == "fmt") F32 = v == "32";
            else if (kv[0] == "count") Count = Between(v, SceneDef.MaxPoints);
            else if (kv[0] == "size")
            {
                // size=512x512 sabit, size=h360 yüksekliği sabit
                if (v.StartsWith("h")) FixedH = Between(v.Substring(1), SceneDef.MaxSize);
                else
                {
                    string[] s = v.Split('x');
                    if (s.Length != 2) throw new FormatException();
                    int a = Between(s[0], SceneDef.MaxSize), b = Between(s[1], SceneDef.MaxSize);
                    FixedW = a;
                    FixedH = b;
                }
            }
        }

        static int Between(string s, int max)
        {
            int n = int.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture);
            if (n < 1 || n > max) throw new FormatException();
            return n;
        }
    }

    /// <summary>Sahne dosyasının ayrıştırılmış hali. GL bilmez; arayüz de motor da bunu okur.</summary>
    public class SceneDef
    {
        public string Id, Path, Source, Name, Desc = "";
        public int Order = 100;
        public bool User;
        public DateTime Stamp;
        /// <summary>Hazır sahnelerin adı ve açıklaması arayüz diline çevrilir; kullanıcının yazdığı olduğu gibi kalır.</summary>
        public string Title { get { return User || Owned != null ? Name : L.T(Name); } }
        public string About { get { return User || Owned != null ? Desc : L.T(Desc); } }
        /// <summary>Kitaplık öğesiyse gösterdiği dosya, değilse null.</summary>
        public string Owned;
        /// <summary>Yavaş akan sahnenin yeterli bulduğu kare hızı; 0 sınırsız. Güç harcamasını azaltır.</summary>
        public int Rate;

        /// <summary>Bu sahnenin tek bir kullanıcı dosyasını gösteren hali: kendi adı, küçük resmi ve ayarları olur.</summary>
        public SceneDef Own(string id, string file)
        {
            SceneDef d = Parse(id, Source);
            d.Owned = file;
            d.Name = System.IO.Path.GetFileNameWithoutExtension(file);
            d.Desc = file;
            d.Tags = new HashSet<string> { "kendi" };
            d.Order = Order;
            d.Stamp = Stamp;
            return d;
        }

        public HashSet<string> Uses = new HashSet<string>(), Tags = new HashSet<string>();
        public List<Param> Params = new List<Param>();
        public List<PassDef> Passes = new List<PassDef>();
        public string Common = "";
        /// <summary>Üstünde oynanabilen oyunların adları (Oyun.cs).</summary>
        public readonly List<string> Games = new List<string>();
        public string FileKind { get { return Uses.Contains("video") ? "video" : Uses.Contains("photo") ? "photo" : null; } }
        public bool NeedsAudio { get { return Uses.Contains("audio"); } }

        /// <summary>Okunurken atlanan satırların açıklaması; sahne yine de çalışır. Yoksa null.</summary>
        public string Warning;

        static float F(string s)
        {
            float v = float.Parse(s, CultureInfo.InvariantCulture);
            if (float.IsNaN(v) || float.IsInfinity(v)) throw new FormatException();
            return v;
        }

        void Warn(int line, string text) { if (Warning == null) Warning = L.F("Satır {0} anlaşılamadı: {1}", line, text); }

        public static SceneDef Load(string path)
        {
            var d = Parse(System.IO.Path.GetFileNameWithoutExtension(path), File.ReadAllText(path, Encoding.UTF8));
            d.Path = path;
            d.Stamp = File.GetLastWriteTimeUtc(path);
            return d;
        }

        public const int MaxPasses = 16, MaxSize = 8192, MaxPoints = 4000000;

        /// <summary>Hiçbir metinde hata fırlatmaz: anlaşılmayan satır atlanır ve Warning'e yazılır.</summary>
        public static SceneDef Parse(string id, string src)
        {
            src = src ?? "";
            var d = new SceneDef { Id = id, Source = src, Name = id };
            var common = new StringBuilder();
            PassDef cur = null;
            int line = 0;
            foreach (string raw in src.Replace("\r", "").Split('\n'))
            {
                line++;
                string t = raw.Trim();
                Match m;
                if ((m = Regex.Match(t, @"^//\s*@(\w+)\s*(.*)$")).Success)
                {
                    string v = m.Groups[2].Value.Trim();
                    switch (m.Groups[1].Value)
                    {
                        case "name": d.Name = v; break;
                        case "desc": d.Desc = v; break;
                        case "order":
                            int o;
                            if (int.TryParse(v, out o)) d.Order = o;
                            break;
                        case "kare":
                            int rate;
                            if (int.TryParse(v, out rate)) d.Rate = Math.Max(10, Math.Min(60, rate));
                            break;
                        case "oyun":
                            foreach (string u in v.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
                                if (Array.IndexOf(Game.Ids, u) >= 0 && !d.Games.Contains(u)) d.Games.Add(u);
                            if (d.Games.Count > 0) d.Tags.Add("oyun");
                            break;
                        case "tag": foreach (string u in v.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries)) d.Tags.Add(u); break;
                        case "uses": foreach (string u in v.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries)) d.Uses.Add(u); break;
                    }
                }
                else if ((m = Regex.Match(t, @"^uniform\s+(\w+)\s+(\w+)\s*;\s*//\s*@(\w+)\s+""([^""]*)""\s*(.*)$")).Success)
                    try { d.Params.Add(ParseParam(m)); }
                catch (Exception) { d.Warn(line, t); }
                if (t.StartsWith("#pass"))
                {
                    if (d.Passes.Count >= MaxPasses)
                    {
                        d.Warn(line, t);
                        break;
                    }
                    cur = new PassDef { Line = line + 1 };
                    d.Passes.Add(cur);
                    string[] w = t.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (w.Length > 1) cur.Name = w[1];
                    for (int i = 2; i < w.Length; i++)
                    {
                        try { cur.Option(w[i]); }
                        catch (Exception) { d.Warn(line, w[i]); }
                    }
                    if (cur.Name == "points" && cur.Count == 0) cur.Count = 65536;
                    continue;
                }
                if (cur == null) common.Append(raw).Append('\n');
                else cur.Code.Append(raw).Append('\n');
            }
            if (d.Passes.Count == 0)
            {
                var p = new PassDef();
                p.Code = common;
                d.Passes.Add(p);
            }
            else d.Common = common.ToString();
            if (Regex.IsMatch(src, @"\b(iBass|iMid|iTreble|iLevel|iAudio|spectrum)\b")) d.Uses.Add("audio");
            if (Regex.IsMatch(src, @"\biSun\b")) d.Uses.Add("sun");
            return d;
        }

        static Param ParseParam(Match m)
        {
            var p = new Param { Name = m.Groups[2].Value, Kind = m.Groups[3].Value, Label = m.Groups[4].Value };
            string rest = m.Groups[5].Value.Trim();
            string[] w = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (p.Kind == "slider")
            {
                p.Min = F(w[0]);
                p.Max = F(w[1]);
                p.Def = new[] { F(w[2]) };
            }
            else if (p.Kind == "toggle") p.Def = new[] { F(w[0]) };
            else if (p.Kind == "color") p.Def = Hex(w[0]);
            else if (p.Kind == "select")
            {
                var q = Regex.Match(rest, @"^""([^""]*)""\s*(\d+)$");
                p.Options = q.Groups[1].Value.Split('|');
                p.Max = p.Options.Length - 1;
                p.Def = new[] { F(q.Groups[2].Value) };
            }
            else throw new FormatException();
            return p;
        }

        public static float[] Hex(string h)
        {
            h = h.TrimStart('#');
            int v = int.Parse(h, NumberStyles.HexNumber);
            return new[] { ((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f };
        }
    }

    /// <summary>Derlenmiş GPU programları.</summary>
    class SceneProgram
    {
        public SceneDef Def;
        public uint[] Prog;
        public string Error;
        public double Used;
        int[][] loc, param;

        // Sıra, SceneInst.Render içindeki gönderimlerle aynıdır.
        internal enum U
        {
            Resolution, Time, TimeDelta, FrameRate, Frame, SampleRate, Mouse, Date, Cursor, CursorVel, Click, Sun, Bass, Mid, Treble, Level, Channel0,
                Channel1, Channel2, Channel3, ChannelResolution, Audio, Points, Noise, Photo, VideoY, VideoUV, PhotoAspect, Video, Span
        }

        static readonly string[] Names = Enum.GetNames(typeof(U)).Select(delegate(string n) { return "i" + n; }).ToArray();

        const string Vert = "#version 330 core\nvoid main(){ vec2 p=vec2((gl_VertexID<<1)&2, gl_VertexID&2); gl_Position=vec4(p*2.-1.,0,1); }";
        const string Head = @"#version 330 core
precision highp float; precision highp int;
uniform vec3 iResolution; uniform float iTime, iTimeDelta, iFrameRate; uniform int iFrame; uniform vec4 iMouse, iDate;
uniform sampler2D iChannel0, iChannel1, iChannel2, iChannel3, iAudio, iPoints, iNoise, iPhoto, iVideoY, iVideoUV;
uniform vec2 iSpan; uniform vec3 iChannelResolution[4]; uniform float iChannelTime[4]; uniform float iSampleRate;
uniform float iBass, iMid, iTreble, iLevel, iPhotoAspect;
uniform vec4 iCursor, iClick, iSun, iVideo;
uniform vec2 iCursorVel;
float spectrum(float x){ return texture(iAudio, vec2(clamp(x,0.,1.)*.984+.008, .5)).r; }
";
        public static SceneProgram Compile(SceneDef d)
        {
            var s = new SceneProgram { Def = d, Prog = new uint[d.Passes.Count], loc = new int[d.Passes.Count][], param = new int[d.Passes.Count][] };
            for (int i = 0; i < d.Passes.Count; i++)
            {
                PassDef p = d.Passes[i];
                string common = Head + "#line 1\n" + d.Common + "\n#line " + p.Line + "\n" + p.Code;
                string vs = Vert, fs;
                if (p.Name == "points")
                {
                    vs = common + "\nout vec4 v_col; void main(){ vec2 q=vec2(9.); float s=1.; vec4 c=vec4(0.); mainPoint(gl_VertexID,q,s,c); v_col=c; gl_PointSize=s; gl_Position=vec4(q*2.-1.,0.,1.); }";
                    fs = "#version 330 core\nin vec4 v_col; out vec4 o; void main(){ vec2 d=gl_PointCoord*2.-1.; float a=max(0.,1.-dot(d,d)); o=v_col*a; }";
                }
                else
                    fs = common + "\nout vec4 _out; void main(){ vec4 c=vec4(0.,0.,0.,1.); mainImage(c, gl_FragCoord.xy + iSpan); "
                        + (p.Name == "image" ? "c.a=1.; if(any(isnan(c))) c=vec4(0,0,0,1);" : "") + " _out=c; }";
                string err;
                s.Prog[i] = GL.Program(vs, fs, out err);
                if (s.Prog[i] == 0)
                {
                    s.Error = (d.Passes.Count > 1 ? "[" + p.Name + "] " : "") + err;
                    s.Dispose();
                    return s;
                }
                uint prog = s.Prog[i];
                s.loc[i] = Names.Select(delegate(string n) { return GL.glGetUniformLocation(prog, n); }).ToArray();
                s.param[i] = d.Params.Select(delegate(Param q) { return GL.glGetUniformLocation(prog, q.Name); }).ToArray();
            }
            return s;
        }

        public int Loc(int pass, U u) { return loc[pass][(int)u]; }
        public int ParamLoc(int pass, int i) { return param[pass][i]; }
        public void Dispose()
        {
            for (int i = 0; i < Prog.Length; i++)
                if (Prog[i] != 0)
                {
                    GL.glDeleteProgram(Prog[i]);
                    Prog[i] = 0;
                }
        }
    }

    struct FrameInput
    {
        public float Cx, Cy, Vx, Vy, Presence, Down, ClickX, ClickY, ClickAge;
        public float[] Sun;
        public float[] Date;
        public float Bass, Mid, Treble, Level;
        public uint AudioTex, NoiseTex;
        /// <summary>Ekranlara yayılırken bütün resmin boyu ve bu yüzeyin soldan, alttan uzaklığı (piksel). Boy 0 ise yayılmaz.</summary>
        public int SpanW, SpanH, SpanX, SpanY;
    }

    /// <summary>Bir sahnenin tek bir yüzeydeki (ekran, küçük resim, önizleme) çalışan kopyası.</summary>
    class SceneInst
    {
        public SceneProgram P;
        public double Time;
        public int Frame;
        public uint Output;
        public int W, H;
        public string LastFile;
        public double FileAt = -9;
        class Buf
        {
            public uint A, B;
            public int W, H;
            public uint Cur { get { return A; } }
        }
        Buf[] bufs;
        uint fbo;
        public Media Media;
        float mx, my, mdx, mdy;

        public SceneInst(SceneProgram p)
        {
            P = p;
            bufs = new Buf[p.Def.Passes.Count];
            for (int i = 0; i < bufs.Length; i++) bufs[i] = new Buf();
            GL.glGenFramebuffers(1, out fbo);
        }

        Buf Named(string n)
        {
            for (int i = 0; i < bufs.Length; i++)
                if (P.Def.Passes[i].Name == n) return bufs[i];
            return null;
        }

        void Ensure(Buf b, PassDef p, int w, int h)
        {
            if (b.W == w && b.H == h && b.A != 0) return;
            GL.Del(ref b.A);
            GL.Del(ref b.B);
            b.W = w;
            b.H = h;
            b.A = Make(p, w, h);
            bool feedback = p.Name != "image" && p.Name != "points";
            if (feedback) b.B = Make(p, w, h);
        }
        uint Make(PassDef p, int w, int h)
        {
            uint t = GL.Tex(w, h, p.F32 ? GL.RGBA32F : p.Name == "image" ? GL.RGB10A2 : GL.RGBA16F, GL.RGBA, GL.FLOAT, IntPtr.Zero, true, false,
                false);
            GL.glBindFramebuffer(GL.FB, fbo);
            GL.glFramebufferTexture2D(GL.FB, 0x8CE0, GL.TEX2D, t, 0);
            GL.glClearColor(0, 0, 0, 0);
            GL.glClear(0x4000);
            return t;
        }

        public void Render(int w, int h, double dt, ref FrameInput f, Func<string, float[]> value)
        {
            W = w;
            H = h;
            Time += dt;
            float fdt = (float)Math.Max(dt, 1e-4);
            var def = P.Def;
            for (int i = 0; i < bufs.Length; i++)
            {
                PassDef p = def.Passes[i];
                Buf b = bufs[i];
                int pw = Math.Max(1, (int)(w * p.Scale)), ph = Math.Max(1, (int)(h * p.Scale));
                if (p.FixedH > 0)
                {
                    ph = p.FixedH;
                    pw = p.FixedW > 0 ? p.FixedW : Math.Max(1, (int)Math.Round((double)p.FixedH * w / h));
                }
                Ensure(b, p, pw, ph);
                uint target = b.B != 0 ? b.B : b.A;
                GL.glBindFramebuffer(GL.FB, fbo);
                GL.glFramebufferTexture2D(GL.FB, 0x8CE0, GL.TEX2D, target, 0);
                GL.glViewport(0, 0, pw, ph);
                GL.glUseProgram(P.Prog[i]);

                if (f.Down > 0)
                {
                    mx = f.Cx * (f.SpanW > 0 ? f.SpanW : pw);
                    my = f.Cy * (f.SpanW > 0 ? f.SpanH : ph);
                    if (mdx <= 0)
                    {
                        mdx = mx;
                        mdy = my;
                    }
                }
                else mdx = -Math.Abs(mdx);
                Uniforms(i, pw, ph, fdt, ref f, value);
                Textures(i, b, ref f);

                if (p.Name == "points")
                {
                    GL.glClearColor(0, 0, 0, 0);
                    GL.glClear(0x4000);
                    GL.glEnable(0x0BE2);
                    GL.glBlendFunc(1, 1);
                    GL.glDrawArrays(0, 0, p.Count);
                    GL.glDisable(0x0BE2);
                }
                else GL.glDrawArrays(4, 0, 3);
                if (b.B != 0)
                {
                    uint t = b.A;
                    b.A = b.B;
                    b.B = t;
                }
            }
            Output = bufs[bufs.Length - 1].Cur;
            Frame++;
        }

        static void Set1(int l, float v) { if (l >= 0) GL.glUniform1f(l, v); }
        static void SetI(int l, int v) { if (l >= 0) GL.glUniform1i(l, v); }
        static void Set4(int l, float a, float b, float c, float d) { if (l >= 0) GL.glUniform4f(l, a, b, c, d); }
        static void Tex(int l, int unit, uint t)
        {
            if (l < 0) return;
            GL.Bind(unit, t);
            GL.glUniform1i(l, unit);
        }
        int At(SceneProgram.U u) { return P.Loc(pass, u); }
        int pass;
        readonly float[] res = new float[12];
        static readonly string[] Channels = { "A", "B", "C", "D" };

        void Uniforms(int i, int w, int h, float dt, ref FrameInput f, Func<string, float[]> value)
        {
            pass = i;
            bool span = f.SpanW > 0;
            if (At(SceneProgram.U.Resolution) >= 0)
                GL.glUniform3f(At(SceneProgram.U.Resolution), span ? f.SpanW : w, span ? f.SpanH : h, 1);
            if (At(SceneProgram.U.Span) >= 0) GL.glUniform2f(At(SceneProgram.U.Span), f.SpanX, f.SpanY);
            Set1(At(SceneProgram.U.Time), (float)Time);
            Set1(At(SceneProgram.U.TimeDelta), dt);
            Set1(At(SceneProgram.U.FrameRate), 1f / dt);
            SetI(At(SceneProgram.U.Frame), Frame);
            Set1(At(SceneProgram.U.SampleRate), 48000);
            Set4(At(SceneProgram.U.Mouse), mx, my, mdx, -Math.Abs(mdy));
            Set4(At(SceneProgram.U.Date), f.Date[0], f.Date[1], f.Date[2], f.Date[3]);
            Set4(At(SceneProgram.U.Cursor), f.Cx, f.Cy, f.Down, f.Presence);
            if (At(SceneProgram.U.CursorVel) >= 0) GL.glUniform2f(At(SceneProgram.U.CursorVel), f.Vx, f.Vy);
            Set4(At(SceneProgram.U.Click), f.ClickX, f.ClickY, f.ClickAge, 0);
            Set4(At(SceneProgram.U.Sun), f.Sun[0], f.Sun[1], f.Sun[2], f.Sun[3]);
            Set1(At(SceneProgram.U.Bass), f.Bass);
            Set1(At(SceneProgram.U.Mid), f.Mid);
            Set1(At(SceneProgram.U.Treble), f.Treble);
            Set1(At(SceneProgram.U.Level), f.Level);
            List<Param> ps = P.Def.Params;
            for (int k = 0; k < ps.Count; k++)
            {
                int l = P.ParamLoc(i, k);
                if (l < 0) continue;
                float[] v = value(ps[k].Name) ?? ps[k].Def;
                if (ps[k].Kind == "color") GL.glUniform3f(l, v[0], v[1], v[2]);
                else GL.glUniform1f(l, v[0]);
            }
        }

        void Textures(int i, Buf target, ref FrameInput f)
        {
            bool multi = P.Def.Passes.Count > 1;
            for (int c = 0; c < 4; c++)
            {
                Buf src = multi ? Named(Channels[c]) : null;
                bool sized = src != null && src.W > 0;
                res[c * 3] = sized ? src.W : 256;
                res[c * 3 + 1] = sized ? src.H : 256;
                res[c * 3 + 2] = 1;
                Tex(At(SceneProgram.U.Channel0 + c), c, src != null && src.Cur != 0 ? src.Cur : f.NoiseTex);
            }
            if (At(SceneProgram.U.ChannelResolution) >= 0)
                GL.glUniform3fv(At(SceneProgram.U.ChannelResolution), 4, res);
            Buf pts = multi ? Named("points") : null;
            Tex(At(SceneProgram.U.Audio), 4, f.AudioTex);
            Tex(At(SceneProgram.U.Points), 5, pts != null && pts != target && pts.Cur != 0 ? pts.Cur : f.NoiseTex);
            Tex(At(SceneProgram.U.Noise), 6, f.NoiseTex);
            uint m0 = Media != null ? Media.T0 : f.NoiseTex, m1 = Media != null && Media.T1 != 0 ? Media.T1 : f.NoiseTex;
            Tex(At(SceneProgram.U.Photo), 7, m0);
            Tex(At(SceneProgram.U.VideoY), 7, m0);
            Tex(At(SceneProgram.U.VideoUV), 8, m1);
            Set1(At(SceneProgram.U.PhotoAspect), Media != null ? Media.Aspect : 0);
            if (Media != null) Set4(At(SceneProgram.U.Video), Media.CropX, Media.CropY, Media.Hd, Media.Ready);
        }

        /// <summary>Kendi geçmişini okumayan sahnelerin tamponları çizim durunca bırakılır; ilk karede yeniden açılır.</summary>
        public void Trim()
        {
            if (P.Def.Passes.Count > 1) return;
            foreach (Buf b in bufs)
            {
                GL.Del(ref b.A);
                GL.Del(ref b.B);
                b.W = b.H = 0;
            }
            Output = 0;
        }

        public void Dispose()
        {
            foreach (Buf b in bufs)
            {
                GL.Del(ref b.A);
                GL.Del(ref b.B);
            }
            if (fbo != 0)
            {
                GL.glDeleteFramebuffers(1, ref fbo);
                fbo = 0;
            }
            if (Media != null)
            {
                Media.Release();
                Media = null;
            }
        }
    }
}
