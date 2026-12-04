// PrintVoz - bolinha flutuante que tira prints e salva com numero + data + descricao automatica.
// Compila com o csc.exe que ja vem no Windows 10 (C# 5, .NET Framework 4.x). Sem dependencias externas.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace BolinhaPrint
{
    static class Native
    {
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] public static extern bool BitBlt(IntPtr hdcDest, int xDest, int yDest, int w, int h, IntPtr hdcSrc, int xSrc, int ySrc, int rop);
        public const int SRCCOPY = 0x00CC0020, CAPTUREBLT = 0x40000000;
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10;
        public const int WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80, WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20;
        public const int ULW_ALPHA = 2;
        [StructLayout(LayoutKind.Sequential)] public struct PT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct SZ { public int W, H; }
        [StructLayout(LayoutKind.Sequential)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
        [StructLayout(LayoutKind.Sequential)] public struct BMI { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPels, biYPels, biClrUsed, biClrImportant; }
        [DllImport("user32.dll", SetLastError = true)] public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref PT pptDst, ref SZ psize, IntPtr hdcSrc, ref PT pptSrc, int crKey, ref BLEND pblend, int dwFlags);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BMI bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_NOREPEAT = 0x4000;
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        public const uint WM_CLOSE = 0x0010;

        // Pede para a janela principal do programa fechar, mesmo escondida na bandeja (nao forca).
        public static void AskToClose(int processId, string titleStart)
        {
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint p; GetWindowThreadProcessId(h, out p);
                if (p == (uint)processId)
                {
                    StringBuilder s = new StringBuilder(300);
                    GetWindowText(h, s, 300);
                    if (s.ToString().StartsWith(titleStart, StringComparison.Ordinal)) PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                }
                return true;
            }, IntPtr.Zero);
        }
    }

    // Teclas de atalho oferecidas na tela de configuracao.
    static class HotKeys
    {
        public const string None = "Nenhuma";
        public static string[] Names()
        {
            List<string> l = new List<string>();
            l.Add(None);
            for (int i = 1; i <= 12; i++) l.Add("F" + i);
            l.Add("Print Screen");
            l.Add("Scroll Lock");
            l.Add("Pause/Break");
            return l.ToArray();
        }
        public static uint Vk(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            if (name.Length >= 2 && name[0] == 'F')
            {
                int n;
                if (int.TryParse(name.Substring(1), out n) && n >= 1 && n <= 12) return (uint)(0x70 + n - 1);
            }
            if (name == "Print Screen") return 0x2C;
            if (name == "Scroll Lock") return 0x91;
            if (name == "Pause/Break") return 0x13;
            return 0;
        }
    }

    static class Log
    {
        public static void Write(string s)
        {
            try
            {
                Directory.CreateDirectory(Config.Dir);
                File.AppendAllText(Path.Combine(Config.Dir, "log.txt"),
                    DateTime.Now.ToString("s", CultureInfo.InvariantCulture) + " " + s + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }
    }

    static class Crypto
    {
        public static string Protect(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            byte[] b = ProtectedData.Protect(Encoding.UTF8.GetBytes(s), null, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(b);
        }
        public static string Unprotect(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            try
            {
                byte[] b = ProtectedData.Unprotect(Convert.FromBase64String(s), null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(b);
            }
            catch { return ""; }
        }
    }

    class Config
    {
        public string Folder;
        public bool CropMode;
        public bool AskBeforeSave;
        public bool UseAI = true;
        public string KeyProtected = "";
        public int NextNumber = 1;
        public int BallX = int.MinValue;
        public int BallY = int.MinValue;
        public string Model = "claude-haiku-5-5";
        public string HotKey = "F9";
        public string HotKey2 = "F8";                         // atalho do ditado
        public bool ShowMic = true;
        public string GroqKeyProtected = "";
        public string GroqModel = "whisper-large-v3-turbo";
        public string Language = "pt";
        public bool Vertical;                                 // bolinhas empilhadas (uma sobre a outra)
        public int IdleStopSeconds = 10;                      // desliga o ditado apos tanto silencio (0 = nunca)
        public bool ShowObs = ObsController.Installed();      // bolinhas da camera virtual (OBS)
        public string VideoFile = "";                         // video gravado atual (camera virtual)
        public int CamRecSeconds = 90;                        // duracao da gravacao da webcam
        public bool StartupAsked;                             // ja configurou o inicio automatico na 1a vez
        // Chave do Groq embutida (opcional; gratis em console.groq.com/keys).
        const string EmbeddedGroqKey = "";
        // (Versao publica: sem chave embutida.)
        const string EmbeddedKey = "";

        public static string Dir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BolinhaPrint"); }
        }
        static string FilePath { get { return Path.Combine(Dir, "config.json"); } }

        public string StoredKey() { return Crypto.Unprotect(KeyProtected); }
        public void SetKey(string k) { KeyProtected = Crypto.Protect((k ?? "").Trim()); }
        public string StoredGroqKey() { return Crypto.Unprotect(GroqKeyProtected); }
        public void SetGroqKey(string k) { GroqKeyProtected = Crypto.Protect((k ?? "").Trim()); }
        public string GetGroqKey()
        {
            string k = StoredGroqKey();
            if (k.Length == 0) k = EmbeddedGroqKey;
            if (k.Length == 0) k = Environment.GetEnvironmentVariable("GROQ_API_KEY") ?? "";
            return k.Trim();
        }

        public string GetKey()
        {
            string k = StoredKey();                       // 1) chave digitada nas configuracoes
            if (k.Length == 0) k = EmbeddedKey;           // 2) chave embutida no programa
            if (k.Length == 0) k = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY") ?? "";
            return k.Trim();
        }

        static string Str(Dictionary<string, object> d, string k, string def)
        {
            object o; if (d.TryGetValue(k, out o) && o != null) return o.ToString(); return def;
        }
        static bool Bool(Dictionary<string, object> d, string k, bool def)
        {
            object o; if (d.TryGetValue(k, out o) && o is bool) return (bool)o; return def;
        }
        static int Int(Dictionary<string, object> d, string k, int def)
        {
            object o; if (d.TryGetValue(k, out o) && o != null) { try { return Convert.ToInt32(o); } catch { } } return def;
        }

        public static Config Load()
        {
            Config c = new Config();
            c.Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Prints");
            try
            {
                if (File.Exists(FilePath))
                {
                    Dictionary<string, object> d = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(FilePath, Encoding.UTF8)) as Dictionary<string, object>;
                    if (d != null)
                    {
                        c.Folder = Str(d, "Folder", c.Folder);
                        c.CropMode = Bool(d, "CropMode", c.CropMode);
                        c.AskBeforeSave = Bool(d, "AskBeforeSave", c.AskBeforeSave);
                        c.UseAI = Bool(d, "UseAI", c.UseAI);
                        c.KeyProtected = Str(d, "KeyProtected", "");
                        c.NextNumber = Math.Max(1, Int(d, "NextNumber", 1));
                        c.BallX = Int(d, "BallX", int.MinValue);
                        c.BallY = Int(d, "BallY", int.MinValue);
                        c.Model = Str(d, "Model", c.Model);
                        c.HotKey = Str(d, "HotKey", c.HotKey);
                        c.HotKey2 = Str(d, "HotKey2", c.HotKey2);
                        c.ShowMic = Bool(d, "ShowMic", c.ShowMic);
                        c.GroqKeyProtected = Str(d, "GroqKeyProtected", "");
                        c.GroqModel = Str(d, "GroqModel", c.GroqModel);
                        c.Language = Str(d, "Language", c.Language);
                        c.Vertical = Bool(d, "Vertical", c.Vertical);
                        c.IdleStopSeconds = Math.Max(0, Math.Min(600, Int(d, "IdleStopSeconds", c.IdleStopSeconds)));
                        c.StartupAsked = Bool(d, "StartupAsked", c.StartupAsked);
                        c.ShowObs = Bool(d, "ShowObs", c.ShowObs);
                        c.VideoFile = Str(d, "VideoFile", c.VideoFile);
                        c.CamRecSeconds = Math.Max(10, Math.Min(900, Int(d, "CamRecSeconds", c.CamRecSeconds)));
                    }
                }
            }
            catch (Exception ex) { Log.Write("Config.Load: " + ex); }
            return c;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["Folder"] = Folder;
                d["CropMode"] = CropMode;
                d["AskBeforeSave"] = AskBeforeSave;
                d["UseAI"] = UseAI;
                d["KeyProtected"] = KeyProtected;
                d["NextNumber"] = NextNumber;
                d["BallX"] = BallX;
                d["BallY"] = BallY;
                d["Model"] = Model;
                d["HotKey"] = HotKey;
                d["HotKey2"] = HotKey2;
                d["ShowMic"] = ShowMic;
                d["GroqKeyProtected"] = GroqKeyProtected;
                d["GroqModel"] = GroqModel;
                d["Language"] = Language;
                d["Vertical"] = Vertical;
                d["IdleStopSeconds"] = IdleStopSeconds;
                d["StartupAsked"] = StartupAsked;
                d["ShowObs"] = ShowObs;
                d["VideoFile"] = VideoFile;
                d["CamRecSeconds"] = CamRecSeconds;
                File.WriteAllText(FilePath, new JavaScriptSerializer().Serialize(d), Encoding.UTF8);
            }
            catch (Exception ex) { Log.Write("Config.Save: " + ex); }
        }
    }

    static class Naming
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Build(int n, DateTime when, string desc)
        {
            string name = n.ToString("0000", Inv) + " - " + when.ToString("yyyy-MM-dd HH-mm-ss", Inv);
            if (!string.IsNullOrEmpty(desc)) name += " - " + desc;
            return name + ".png";
        }

        // Deixa a descricao segura para nome de arquivo: ate 5 palavras, sem caracteres proibidos.
        public static string CleanDescription(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            foreach (char c in "\\/:*?\"<>|") s = s.Replace(c.ToString(), ""); // proibidos no Windows
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c.ToString(), "");
            string[] words = s.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int take = Math.Min(5, words.Length);
            string r = string.Join(" ", words, 0, take).Trim().TrimEnd('.', ' ', ',', ';', ':');
            if (r.Length > 50) r = r.Substring(0, 50).TrimEnd(new char[] { ' ', '.', ',' });
            return r;
        }
    }

    static class Ai
    {
        const string Prompt = "Descreva o conteúdo principal deste print de tela em português do Brasil, em no máximo 5 palavras. " +
                              "Responda somente com a descrição, sem pontuação final, sem aspas e sem explicações.";

        static byte[] ToJpeg(Bitmap src, int maxW, long quality)
        {
            int w = src.Width, h = src.Height;
            if (w > maxW) { h = (int)((long)h * maxW / w); w = maxW; }
            using (Bitmap b = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(src, 0, 0, w, h);
                }
                ImageCodecInfo codec = null;
                foreach (ImageCodecInfo ci in ImageCodecInfo.GetImageEncoders())
                    if (ci.MimeType == "image/jpeg") codec = ci;
                EncoderParameters ps = new EncoderParameters(1);
                ps.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                using (MemoryStream ms = new MemoryStream())
                {
                    b.Save(ms, codec, ps);
                    return ms.ToArray();
                }
            }
        }

        internal static string ErrorFromBody(string body)
        {
            try
            {
                Dictionary<string, object> d = new JavaScriptSerializer().DeserializeObject(body) as Dictionary<string, object>;
                if (d != null && d.ContainsKey("error"))
                {
                    Dictionary<string, object> e = d["error"] as Dictionary<string, object>;
                    if (e != null && e.ContainsKey("message")) return Convert.ToString(e["message"]);
                }
            }
            catch { }
            return body;
        }

        // Devolve a descricao (ja limpa) ou "" em caso de falha, com a causa em 'error'.
        public static string Describe(Bitmap src, string key, string model, out string error)
        {
            error = null;
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
                byte[] jpg = ToJpeg(src, 1400, 72);

                Dictionary<string, object> source = new Dictionary<string, object>();
                source["type"] = "base64";
                source["media_type"] = "image/jpeg";
                source["data"] = Convert.ToBase64String(jpg);
                Dictionary<string, object> img = new Dictionary<string, object>();
                img["type"] = "image";
                img["source"] = source;
                Dictionary<string, object> txt = new Dictionary<string, object>();
                txt["type"] = "text";
                txt["text"] = Prompt;
                Dictionary<string, object> msg = new Dictionary<string, object>();
                msg["role"] = "user";
                msg["content"] = new object[] { img, txt };
                Dictionary<string, object> body = new Dictionary<string, object>();
                body["model"] = model;
                body["max_tokens"] = 40;
                body["messages"] = new object[] { msg };

                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = int.MaxValue;
                byte[] data = Encoding.UTF8.GetBytes(ser.Serialize(body));

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://api.anthropic.com/v1/messages");
                req.Method = "POST";
                req.ContentType = "application/json";
                req.Timeout = 25000;
                req.UserAgent = "PrintVoz/1.0";
                req.ReadWriteTimeout = 25000;
                req.Headers["x-api-key"] = key;
                req.Headers["anthropic-version"] = "2023-06-01";
                req.ContentLength = data.Length;
                using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);

                string text;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    text = r.ReadToEnd();

                Dictionary<string, object> res = ser.DeserializeObject(text) as Dictionary<string, object>;
                System.Collections.IEnumerable content = (res != null && res.ContainsKey("content")) ? res["content"] as System.Collections.IEnumerable : null;
                if (content != null)
                {
                    foreach (object o in content)
                    {
                        Dictionary<string, object> part = o as Dictionary<string, object>;
                        if (part != null && part.ContainsKey("text"))
                        {
                            string clean = Naming.CleanDescription(Convert.ToString(part["text"]));
                            if (clean.Length > 0) return clean;
                        }
                    }
                }
                error = "resposta vazia do serviço de descrição";
                return "";
            }
            catch (WebException wex)
            {
                string detail = wex.Message;
                try
                {
                    if (wex.Response != null)
                    {
                        using (StreamReader r = new StreamReader(wex.Response.GetResponseStream(), Encoding.UTF8))
                            detail = "HTTP " + (int)((HttpWebResponse)wex.Response).StatusCode + ": " + ErrorFromBody(r.ReadToEnd());
                    }
                }
                catch { }
                Log.Write("Ai.Describe: " + detail);
                error = detail.Length > 140 ? detail.Substring(0, 140) : detail;
                return "";
            }
            catch (Exception ex)
            {
                Log.Write("Ai.Describe: " + ex);
                error = ex.Message;
                return "";
            }
        }
    }

    static class Startup
    {
        public const string AppName = "PrintVoz";
        static string Lnk
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "PrintVoz.lnk"); }
        }
        static string OldLnk
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "BolinhaPrint.lnk"); }
        }
        public static bool IsOn() { return File.Exists(Lnk); }

        static void MakeLink(string lnk)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object sh = Activator.CreateInstance(t);
            object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            Type st = sc.GetType();
            string exe = Application.ExecutablePath;
            st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { exe });
            st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(exe) });
            st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { exe + ",0" });
            st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { AppName });
            st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }

        public static void Set(bool on)
        {
            try
            {
                if (on) MakeLink(Lnk);
                else if (File.Exists(Lnk)) File.Delete(Lnk);
            }
            catch (Exception ex) { Log.Write("Startup.Set: " + ex); }
        }

        // Na 1a execucao liga o inicio automatico; nas seguintes so atualiza o caminho (se a pasta foi movida).
        public static void EnsureDefault(Config cfg)
        {
            try { if (File.Exists(OldLnk)) { File.Delete(OldLnk); cfg.StartupAsked = false; } } catch { }   // atalho da versao antiga (Bolinha de Print)
            if (!cfg.StartupAsked) { cfg.StartupAsked = true; Set(true); cfg.Save(); }
            else if (IsOn()) Set(true);
        }

        public static bool CreateDesktopShortcut()
        {
            try
            {
                string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk");
                MakeLink(p);
                return File.Exists(p);
            }
            catch (Exception ex) { Log.Write("CreateDesktopShortcut: " + ex); return false; }
        }
    }

    // ===================== DITADO POR VOZ =====================

    static class WinMm
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct WAVEFORMATEX
        {
            public ushort wFormatTag, nChannels;
            public uint nSamplesPerSec, nAvgBytesPerSec;
            public ushort nBlockAlign, wBitsPerSample, cbSize;
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct WAVEHDR
        {
            public IntPtr lpData;
            public uint dwBufferLength, dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags, dwLoops;
            public IntPtr lpNext, reserved;
        }
        [DllImport("winmm.dll")] public static extern int waveInGetNumDevs();
        [DllImport("winmm.dll")] public static extern int waveInOpen(out IntPtr hWaveIn, uint deviceId, ref WAVEFORMATEX fmt, IntPtr callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll")] public static extern int waveInPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] public static extern int waveInUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] public static extern int waveInAddBuffer(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] public static extern int waveInStart(IntPtr h);
        [DllImport("winmm.dll")] public static extern int waveInStop(IntPtr h);
        [DllImport("winmm.dll")] public static extern int waveInReset(IntPtr h);
        [DllImport("winmm.dll")] public static extern int waveInClose(IntPtr h);
    }

    // Gravador de verdade: grava direto no disco e atualiza o cabecalho a cada 5 s (nao perde nada se o programa fechar).
    class WavFile
    {
        FileStream fs;
        long data;
        DateTime lastHdr = DateTime.Now;
        public WavFile(string path, int rate)
        {
            fs = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.Read);
            byte[] h = Wav.Wrap(new byte[0], rate);
            fs.Write(h, 0, h.Length);
        }
        public double Seconds { get { return data / 32000.0; } }
        public void Write(byte[] b)
        {
            fs.Write(b, 0, b.Length);
            data += b.Length;
            if ((DateTime.Now - lastHdr).TotalSeconds >= 5) FixHeader();
        }
        void FixHeader()
        {
            fs.Flush();
            long pos = fs.Position;
            BinaryWriter w = new BinaryWriter(fs);
            fs.Seek(4, SeekOrigin.Begin); w.Write((int)(36 + data));
            fs.Seek(40, SeekOrigin.Begin); w.Write((int)data);
            w.Flush();
            fs.Seek(pos, SeekOrigin.Begin);
            fs.Flush();
            lastHdr = DateTime.Now;
        }
        public void Close() { try { FixHeader(); } finally { fs.Close(); } }
    }

    static class Wav
    {
        public static byte[] Wrap(byte[] pcm, int rate)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                BinaryWriter w = new BinaryWriter(ms);
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + pcm.Length);
                w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16);
                w.Write((short)1);      // PCM
                w.Write((short)1);      // mono
                w.Write(rate);
                w.Write(rate * 2);
                w.Write((short)2);
                w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(pcm.Length);
                w.Write(pcm);
                w.Flush();
                return ms.ToArray();
            }
        }
    }

    // Ganho automatico: amplifica trechos de voz baixa antes de transcrever (microfone com volume baixo).
    static class Agc
    {
        public static int Peak(byte[] pcm)
        {
            int peak = 0;
            for (int i = 0; i + 1 < pcm.Length; i += 2)
            {
                int v = Math.Abs((int)(short)(pcm[i] | (pcm[i + 1] << 8)));
                if (v > peak) peak = v;
            }
            return peak;
        }

        // Leva o pico para ~70% da escala, com ganho maximo de 60x. Retorna o ganho aplicado.
        public static double Normalize(byte[] pcm)
        {
            int peak = Peak(pcm);
            if (peak < 30) return 1.0;                    // silencio digital: nada a fazer
            double gain = 23000.0 / peak;
            if (gain < 1.0) return 1.0;
            if (gain > 60.0) gain = 60.0;
            for (int i = 0; i + 1 < pcm.Length; i += 2)
            {
                int v = (int)Math.Round((short)(pcm[i] | (pcm[i + 1] << 8)) * gain);
                if (v > 32767) v = 32767;
                if (v < -32768) v = -32768;
                pcm[i] = (byte)(v & 0xFF);
                pcm[i + 1] = (byte)((v >> 8) & 0xFF);
            }
            return gain;
        }
    }

    // Corta o audio em frases: so manda para transcricao quando ha voz e uma pausa depois.
    class Segmenter
    {
        public const int Rate = 16000;
        public const int BlockBytes = 3200;            // 100 ms de audio (16 kHz, 16 bits, mono)
        const int PreRoll = 3, SilenceEnd = 8, MaxBlocks = 280, MinVoiced = 3;

        public event Action<byte[]> Chunk;
        List<byte[]> pre = new List<byte[]>();
        MemoryStream cur;
        bool speaking;
        int silent, voiced, blocks;
        double noise = 0.0008;
        public bool LastVoice;                          // o ultimo bloco tinha voz?

        public static double Rms(byte[] b, int n)
        {
            int cnt = n / 2;
            if (cnt == 0) return 0;
            double sum = 0;
            for (int i = 0; i + 1 < n; i += 2)
            {
                short v = (short)(b[i] | (b[i + 1] << 8));
                sum += (double)v * v;
            }
            return Math.Sqrt(sum / cnt) / 32768.0;
        }

        public double Feed(byte[] block)
        {
            double rms = Rms(block, block.Length);
            double thr = Math.Max(0.0025, noise * 3.0);
            bool isVoice = rms > thr;
            LastVoice = isVoice;
            if (!speaking)
            {
                noise = noise * 0.95 + Math.Min(rms, 0.05) * 0.05;
                if (isVoice)
                {
                    speaking = true;
                    cur = new MemoryStream();
                    foreach (byte[] p in pre) cur.Write(p, 0, p.Length);
                    blocks = pre.Count + 1;
                    pre.Clear();
                    cur.Write(block, 0, block.Length);
                    silent = 0; voiced = 1;
                }
                else
                {
                    pre.Add(block);
                    if (pre.Count > PreRoll) pre.RemoveAt(0);
                }
            }
            else
            {
                cur.Write(block, 0, block.Length);
                blocks++;
                if (isVoice) { silent = 0; voiced++; } else silent++;
                if (silent >= SilenceEnd || blocks >= MaxBlocks) Emit();
            }
            return rms;
        }

        void Emit()
        {
            speaking = false;
            if (voiced >= MinVoiced && Chunk != null) Chunk(cur.ToArray());
            cur = null;
            silent = 0; voiced = 0; blocks = 0;
        }

        public void Flush() { if (speaking) Emit(); }
    }

    // Transcricao na nuvem (Groq, API compativel com OpenAI/Whisper).
    static class Stt
    {
        public const string DefaultUrl = "https://api.groq.com/openai/v1/audio/transcriptions";

        static void Field(Stream s, string boundary, string name, string value)
        {
            byte[] b = Encoding.UTF8.GetBytes("--" + boundary + "\r\nContent-Disposition: form-data; name=\"" + name + "\"\r\n\r\n" + value + "\r\n");
            s.Write(b, 0, b.Length);
        }

        public static bool IsJunk(string t)
        {
            string l = t.ToLowerInvariant();
            return l.Contains("amara.org") || l.Contains("legendas pela comunidade");
        }

        public static string Transcribe(byte[] pcm, string key, string model, string lang, string url, out string error)
        {
            error = null;
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
                string boundary = "----bolinha" + Guid.NewGuid().ToString("N");
                byte[] wav = Wav.Wrap(pcm, Segmenter.Rate);
                byte[] body;
                using (MemoryStream ms = new MemoryStream())
                {
                    Field(ms, boundary, "model", model);
                    Field(ms, boundary, "language", lang);
                    Field(ms, boundary, "response_format", "json");
                    Field(ms, boundary, "temperature", "0");
                    byte[] head = Encoding.UTF8.GetBytes("--" + boundary + "\r\nContent-Disposition: form-data; name=\"file\"; filename=\"audio.wav\"\r\nContent-Type: audio/wav\r\n\r\n");
                    ms.Write(head, 0, head.Length);
                    ms.Write(wav, 0, wav.Length);
                    byte[] tail = Encoding.UTF8.GetBytes("\r\n--" + boundary + "--\r\n");
                    ms.Write(tail, 0, tail.Length);
                    body = ms.ToArray();
                }

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "POST";
                req.ContentType = "multipart/form-data; boundary=" + boundary;
                req.UserAgent = "PrintVoz/1.0";
                req.Timeout = 30000;
                req.ReadWriteTimeout = 30000;
                req.ServicePoint.Expect100Continue = false;
                req.Headers["Authorization"] = "Bearer " + key;
                req.ContentLength = body.Length;
                using (Stream s = req.GetRequestStream()) s.Write(body, 0, body.Length);

                string text;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    text = r.ReadToEnd();

                Dictionary<string, object> d = new JavaScriptSerializer().DeserializeObject(text) as Dictionary<string, object>;
                if (d != null && d.ContainsKey("text")) return Convert.ToString(d["text"]).Replace("\r", " ").Replace("\n", " ").Trim();
                error = "resposta inesperada do Groq";
                return "";
            }
            catch (WebException wex)
            {
                int code = 0;
                string detail = wex.Message;
                try
                {
                    if (wex.Response != null)
                    {
                        code = (int)((HttpWebResponse)wex.Response).StatusCode;
                        using (StreamReader r = new StreamReader(wex.Response.GetResponseStream(), Encoding.UTF8))
                            detail = Ai.ErrorFromBody(r.ReadToEnd());
                    }
                }
                catch { }
                Log.Write("Stt: HTTP " + code + " " + detail);
                if (code == 401 || code == 403) error = "HTTP " + code + ": chave do Groq inválida ou sem permissão";
                else if (code == 429) error = "HTTP 429: limite grátis do Groq atingido, aguarde um pouco";
                else error = (code > 0 ? "HTTP " + code + ": " : "") + (detail.Length > 120 ? detail.Substring(0, 120) : detail);
                return "";
            }
            catch (Exception ex)
            {
                Log.Write("Stt: " + ex);
                error = ex.Message;
                return "";
            }
        }
    }

    // Digita texto na janela que estiver com o foco (como o Win+H).
    static class Typer
    {
        [StructLayout(LayoutKind.Sequential)]
        struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)]
        struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Explicit)]
        struct INPUTUNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)]
        struct INPUT { public uint type; public INPUTUNION u; }

        [DllImport("user32.dll", SetLastError = true)]
        static extern uint SendInput(uint n, INPUT[] inputs, int size);

        public static bool Send(string text)
        {
            const uint KEYUP = 2, UNICODE = 4;
            List<INPUT> list = new List<INPUT>();
            foreach (char c in text)
            {
                KEYBDINPUT kd = new KEYBDINPUT();
                kd.wScan = c; kd.dwFlags = UNICODE;
                INPUT down = new INPUT(); down.type = 1; down.u = new INPUTUNION(); down.u.ki = kd;
                KEYBDINPUT ku = new KEYBDINPUT();
                ku.wScan = c; ku.dwFlags = UNICODE | KEYUP;
                INPUT up = new INPUT(); up.type = 1; up.u = new INPUTUNION(); up.u.ki = ku;
                list.Add(down); list.Add(up);
            }
            int size = Marshal.SizeOf(typeof(INPUT));
            int sent = 0;
            for (int i = 0; i < list.Count; i += 100)
            {
                int n = Math.Min(100, list.Count - i);
                INPUT[] batch = new INPUT[n];
                list.CopyTo(i, batch, 0, n);
                sent += (int)SendInput((uint)n, batch, size);
            }
            if (sent != list.Count) Log.Write("SendInput: enviou " + sent + " de " + list.Count + " (erro " + Marshal.GetLastWin32Error() + ", tamanho INPUT " + size + ")");
            return sent == list.Count;
        }
    }

    // Converte audio PCM 16 bits (qualquer taxa, 1 ou 2 canais) para 16 kHz mono, em blocos continuos.
    class Resampler
    {
        double ratio, pos;
        short prev;
        public Resampler(int inRate) { ratio = inRate / 16000.0; }

        public byte[] Convert(byte[] data, int channels)
        {
            int frames = data.Length / (2 * channels);
            if (frames == 0) return new byte[0];
            short[] mono = new short[frames];
            for (int f = 0; f < frames; f++)
            {
                int sum = 0;
                for (int c = 0; c < channels; c++)
                {
                    int idx = (f * channels + c) * 2;
                    sum += (short)(data[idx] | (data[idx + 1] << 8));
                }
                mono[f] = (short)(sum / channels);
            }
            List<short> outp = new List<short>();
            double p = pos;
            while (p < frames - 1)
            {
                int i = (int)Math.Floor(p);
                double fr = p - i;
                short a = i < 0 ? prev : mono[i];
                short b = mono[i + 1];
                outp.Add((short)(a + (b - a) * fr));
                p += ratio;
            }
            pos = p - frames;
            prev = mono[frames - 1];
            byte[] res = new byte[outp.Count * 2];
            for (int k = 0; k < outp.Count; k++) { res[2 * k] = (byte)(outp[k] & 0xFF); res[2 * k + 1] = (byte)((outp[k] >> 8) & 0xFF); }
            return res;
        }
    }

    class Dictation
    {
        string key, model, lang;
        Queue<byte[]> q = new Queue<byte[]>();
        AutoResetEvent ev = new AutoResetEvent(false);
        volatile bool stop, recDone;
        public volatile float Level;
        public int IdleStopSeconds;                      // 0 = nunca desliga sozinho
        public bool FileMode;                            // true = gravador de audio (sem transcrever, sem parar)
        public string FilePath;
        public event Action<string, double> Saved;
        WavFile wav;
        public static string RecDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PrintVoz"); }
        }
        public bool WaitStopped(int ms)
        {
            DateTime end = DateTime.Now.AddMilliseconds(ms);
            while (!recDone && DateTime.Now < end) Thread.Sleep(20);
            return recDone;
        }
        volatile bool idleStopped;
        public bool Running { get; private set; }
        public event Action<string> Error;
        public event Action<string> Info;
        public event Action Stopped;

        public Dictation(string apiKey, string whisperModel, string language)
        {
            key = apiKey; model = whisperModel; lang = language;
        }

        public string Start()
        {
            if (WinMm.waveInGetNumDevs() == 0) return "não encontrei nenhum microfone neste computador.";
            Log.Write("Ditado: iniciando, dispositivos de entrada = " + WinMm.waveInGetNumDevs());
            if (FileMode)
            {
                try
                {
                    Directory.CreateDirectory(RecDir);
                    FilePath = Path.Combine(RecDir, "Gravação " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture) + ".wav");
                    wav = new WavFile(FilePath, 16000);
                }
                catch (Exception ex) { return "não consegui criar o arquivo da gravação em " + RecDir + " (" + ex.Message + ")"; }
            }
            Running = true; stop = false; recDone = false;
            Thread rec = new Thread(RecordLoop); rec.IsBackground = true; rec.Start();
            if (!FileMode) { Thread wk = new Thread(WorkLoop); wk.IsBackground = true; wk.Start(); }
            return null;
        }

        public void Stop() { stop = true; Running = false; }

        void RaiseError(string msg) { Log.Write("Ditado erro: " + msg); Action<string> h = Error; if (h != null) h(msg); }
        void RaiseInfo(string msg) { Action<string> h = Info; if (h != null) h(msg); }

        void RecordLoop()
        {
            const int N = 6;
            IntPtr hWave = IntPtr.Zero;
            IntPtr[] bufs = new IntPtr[N];
            IntPtr[] hdrs = new IntPtr[N];
            int hdrSize = Marshal.SizeOf(typeof(WinMm.WAVEHDR));
            bool opened = false, failed = false;
            Segmenter seg = new Segmenter();
            seg.Chunk += delegate(byte[] pcm) { lock (q) { q.Enqueue(pcm); } ev.Set(); };
            try
            {
                // Tenta o formato ideal (16 kHz mono) e, se o Windows recusar, outros formatos e dispositivos.
                int[] rates = new int[] { 16000, 44100, 48000, 44100, 48000, 22050, 11025 };
                int[] chans = new int[] { 1, 1, 1, 2, 2, 1, 1 };
                List<uint> devs = new List<uint>();
                devs.Add(0xFFFFFFFF);
                int nDev = WinMm.waveInGetNumDevs();
                for (int d = 0; d < nDev && d < 4; d++) devs.Add((uint)d);
                int inRate = 16000, inCh = 1, lastErr = 0;
                foreach (uint dev in devs)
                {
                    for (int k = 0; k < rates.Length && !opened; k++)
                    {
                        WinMm.WAVEFORMATEX fmt = new WinMm.WAVEFORMATEX();
                        fmt.wFormatTag = 1; fmt.nChannels = (ushort)chans[k]; fmt.nSamplesPerSec = (uint)rates[k];
                        fmt.wBitsPerSample = 16; fmt.nBlockAlign = (ushort)(chans[k] * 2);
                        fmt.nAvgBytesPerSec = (uint)(rates[k] * chans[k] * 2); fmt.cbSize = 0;
                        int r = WinMm.waveInOpen(out hWave, dev, ref fmt, IntPtr.Zero, IntPtr.Zero, 0);
                        Log.Write("waveInOpen(dispositivo " + (dev == 0xFFFFFFFF ? "padrao" : dev.ToString()) + ", " + rates[k] + " Hz, " + chans[k] + " canal) = " + r);
                        if (r == 0) { opened = true; inRate = rates[k]; inCh = chans[k]; }
                        else lastErr = r;
                    }
                    if (opened) break;
                }
                if (!opened)
                {
                    failed = true;
                    RaiseError("não consegui abrir o microfone (erro " + lastErr + "). Veja se ele está ligado, se é o padrão do Windows e se está liberado em Privacidade > Microfone.");
                    return;
                }
                int blockBytes = inRate * inCh * 2 / 10;      // 100 ms
                Resampler rs = (inRate == 16000 && inCh == 1) ? null : new Resampler(inRate);
                for (int i = 0; i < N; i++)
                {
                    bufs[i] = Marshal.AllocHGlobal(blockBytes);
                    WinMm.WAVEHDR h = new WinMm.WAVEHDR();
                    h.lpData = bufs[i];
                    h.dwBufferLength = (uint)blockBytes;
                    hdrs[i] = Marshal.AllocHGlobal(hdrSize);
                    Marshal.StructureToPtr(h, hdrs[i], false);
                    WinMm.waveInPrepareHeader(hWave, hdrs[i], hdrSize);
                    WinMm.waveInAddBuffer(hWave, hdrs[i], hdrSize);
                }
                int st = WinMm.waveInStart(hWave);
                Log.Write("waveInStart = " + st + " (formato " + inRate + " Hz, " + inCh + " canal)");
                RaiseInfo("Ditado ligado. Fale e faça uma pausa curta.");
                int next = 0, count = 0;
                double peak = 0;
                bool warnedMute = false;
                int idleBlocks = 0;
                while (!stop)
                {
                    WinMm.WAVEHDR h = (WinMm.WAVEHDR)Marshal.PtrToStructure(hdrs[next], typeof(WinMm.WAVEHDR));
                    if ((h.dwFlags & 1) == 0) { Thread.Sleep(20); continue; }   // WHDR_DONE
                    int n = (int)h.dwBytesRecorded;
                    byte[] data = new byte[n];
                    Marshal.Copy(bufs[next], data, 0, n);
                    WinMm.waveInAddBuffer(hWave, hdrs[next], hdrSize);
                    next = (next + 1) % N;
                    byte[] block = rs == null ? data : rs.Convert(data, inCh);
                    double rmsNow;
                    if (wav != null)
                    {
                        rmsNow = Segmenter.Rms(block, block.Length);   // gravador: guarda tudo, sem cortar nem parar
                        wav.Write(block);
                    }
                    else
                    {
                        rmsNow = seg.Feed(block);
                        if (seg.LastVoice) idleBlocks = 0; else idleBlocks++;
                        if (IdleStopSeconds > 0 && idleBlocks >= IdleStopSeconds * 10)
                        {
                            idleStopped = true;
                            RaiseInfo("Ditado desligado (" + IdleStopSeconds + " s sem fala). Aperte de novo para voltar.");
                            break;
                        }
                    }
                    Level = (float)Math.Min(1.0, rmsNow * 30.0);
                    count++;
                    if (rmsNow > peak) peak = rmsNow;
                    if (!warnedMute && count == 60)
                    {
                        warnedMute = true;
                        Log.Write("Ditado: pico de volume nos primeiros 6 s = " + peak.ToString("0.0000", CultureInfo.InvariantCulture));
                        if (peak < 0.0004) RaiseError("o microfone está mudo (nenhum sinal). Confira o microfone padrão do Windows e a permissão em Privacidade > Microfone.");
                        else if (peak < 0.02) RaiseError("seu microfone está com volume muito baixo. Aumente em Configurações > Sistema > Som > Entrada (volume 100%). O ditado já amplifica, mas com volume maior fica melhor.");
                    }
                }
                seg.Flush();
            }
            catch (Exception ex)
            {
                failed = true;
                Log.Write("RecordLoop: " + ex);
                RaiseError(ex.Message);
            }
            finally
            {
                if (opened)
                {
                    try { WinMm.waveInStop(hWave); WinMm.waveInReset(hWave); } catch { }
                    for (int i = 0; i < N; i++)
                    {
                        if (hdrs[i] != IntPtr.Zero)
                        {
                            try { WinMm.waveInUnprepareHeader(hWave, hdrs[i], hdrSize); } catch { }
                            Marshal.FreeHGlobal(hdrs[i]);
                        }
                        if (bufs[i] != IntPtr.Zero) Marshal.FreeHGlobal(bufs[i]);
                    }
                    try { WinMm.waveInClose(hWave); } catch { }
                }
                Level = 0;
                Running = false;
                if (wav != null)
                {
                    double secs = wav.Seconds;
                    try { wav.Close(); } catch (Exception ex) { Log.Write("wav.Close: " + ex.Message); }
                    wav = null;
                    if (secs < 0.5) { try { File.Delete(FilePath); } catch { } }
                    else { Action<string, double> sv = Saved; if (sv != null) sv(FilePath, secs); }
                }
                recDone = true;
                ev.Set();
                if (failed || idleStopped) { Action h = Stopped; if (h != null) h(); }
            }
        }

        void WorkLoop()
        {
            try { WorkLoopCore(); }
            catch (Exception ex) { Log.Write("WorkLoop: " + ex); RaiseError("falha ao transcrever: " + ex.Message); }
        }

        void WorkLoopCore()
        {
            while (true)
            {
                byte[] pcm = null;
                lock (q) { if (q.Count > 0) pcm = q.Dequeue(); }
                if (pcm == null)
                {
                    if (recDone)
                    {
                        lock (q) { if (q.Count > 0) continue; }
                        break;
                    }
                    ev.WaitOne(200);
                    continue;
                }
                string err;
                double gain = Agc.Normalize(pcm);
                RaiseInfo("Transcrevendo...");
                string text = Stt.Transcribe(pcm, key, model, lang, Stt.DefaultUrl, out err);
                Log.Write("Ditado: trecho de " + (pcm.Length / 32000.0).ToString("0.0", CultureInfo.InvariantCulture) + " s (ganho " + gain.ToString("0.0", CultureInfo.InvariantCulture) + "x) -> " + (err != null ? "erro: " + err : "[" + text + "]"));
                if (err != null)
                {
                    RaiseError(err);
                    if (err.StartsWith("HTTP 401") || err.StartsWith("HTTP 403")) { stop = true; }
                    continue;
                }
                if (text.Length > 0 && !Stt.IsJunk(text))
                {
                    try
                    {
                        if (!Typer.Send(text + " "))
                            RaiseError("o Windows não deixou digitar nessa janela (se ela estiver aberta como administrador, isso é esperado).");
                    }
                    catch (Exception ex) { Log.Write("Typer: " + ex); RaiseError("falha ao digitar: " + ex.Message); }
                }
            }
        }
    }

    // Bolinha do microfone (fica ao lado da bolinha do print).
    // ===================== BOLINHAS (janela com transparencia por pixel, bordas nitidas) =====================
    abstract class LayeredForm : Form
    {
        public const int S = 44;
        const int SS = 4;                       // super-amostragem: desenha 4x maior e reduz (bordas lisas)
        protected float alpha = 0.38f;
        protected virtual int Dim { get { return S; } }   // tamanho da janela (a bolinha do print e maior, por causa da engrenagem)
        readonly bool layered = Environment.OSVersion.Platform == PlatformID.Win32NT;

        protected LayeredForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(Dim, Dim);
            if (!layered)
            {
                // Caminho antigo (so para testes fora do Windows)
                BackColor = Color.FromArgb(62, 69, 78);
                DoubleBuffered = true;
                Opacity = alpha;
                if (RoundShape)
                    using (GraphicsPath gp = new GraphicsPath())
                    {
                        gp.AddEllipse(0, 0, S, S);
                        Region = new Region(gp);
                    }
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected virtual bool ClickThrough { get { return false; } }
        protected virtual bool RoundShape { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW;
                if (layered) cp.ExStyle |= Native.WS_EX_LAYERED;
                if (ClickThrough) cp.ExStyle |= Native.WS_EX_TRANSPARENT;
                return cp;
            }
        }

        // Desenha em coordenadas 0..44 (a escala ja vem aplicada).
        protected abstract void DrawContent(Graphics g);

        protected void SetAlpha(float a) { alpha = a; Redraw(); }

        protected void Redraw()
        {
            if (!layered) { Opacity = alpha; Invalidate(); return; }
            if (!IsHandleCreated) return;
            try { Push(RenderPixels()); }
            catch (Exception ex) { Log.Write("Redraw: " + ex.Message); }
        }

        // Gera os pixels finais (BGRA pre-multiplicado, 44x44).
        protected byte[] RenderPixels()
        {
            int D = Dim;
            int W = D * SS;
            byte[] dst = new byte[D * D * 4];
            using (Bitmap big = new Bitmap(W, W, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(big))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.ScaleTransform(SS, SS);
                    DrawContent(g);
                }
                BitmapData bd = big.LockBits(new Rectangle(0, 0, W, W), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                byte[] src = new byte[bd.Stride * W];
                Marshal.Copy(bd.Scan0, src, 0, src.Length);
                int stride = bd.Stride;
                big.UnlockBits(bd);
                for (int y = 0; y < D; y++)
                    for (int x = 0; x < D; x++)
                        for (int c = 0; c < 4; c++)
                        {
                            int sum = 0;
                            for (int sy = 0; sy < SS; sy++)
                                for (int sx = 0; sx < SS; sx++)
                                    sum += src[(y * SS + sy) * stride + (x * SS + sx) * 4 + c];
                            dst[(y * D + x) * 4 + c] = (byte)((sum + SS * SS / 2) / (SS * SS));
                        }
            }
            return dst;
        }

        void Push(byte[] px)
        {
            Native.BMI bmi = new Native.BMI();
            bmi.biSize = Marshal.SizeOf(typeof(Native.BMI));
            bmi.biWidth = Dim; bmi.biHeight = -Dim; bmi.biPlanes = 1; bmi.biBitCount = 32;
            IntPtr bits;
            IntPtr screen = Native.GetDC(IntPtr.Zero);
            IntPtr mem = Native.CreateCompatibleDC(screen);
            IntPtr hbm = Native.CreateDIBSection(screen, ref bmi, 0, out bits, IntPtr.Zero, 0);
            if (hbm == IntPtr.Zero || bits == IntPtr.Zero)
            {
                Native.DeleteDC(mem); Native.ReleaseDC(IntPtr.Zero, screen);
                throw new Exception("CreateDIBSection falhou");
            }
            IntPtr old = Native.SelectObject(mem, hbm);
            try
            {
                Marshal.Copy(px, 0, bits, px.Length);
                Native.PT dst = new Native.PT(); dst.X = Left; dst.Y = Top;
                Native.PT src = new Native.PT();
                Native.SZ size = new Native.SZ(); size.W = Dim; size.H = Dim;
                Native.BLEND bl = new Native.BLEND();
                bl.Op = 0; bl.Flags = 0; bl.Alpha = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(alpha * 255f))); bl.Format = 1; // AC_SRC_ALPHA
                if (!Native.UpdateLayeredWindow(Handle, screen, ref dst, ref size, mem, ref src, 0, ref bl, Native.ULW_ALPHA))
                    Log.Write("UpdateLayeredWindow falhou: " + Marshal.GetLastWin32Error());
            }
            finally
            {
                Native.SelectObject(mem, old);
                Native.DeleteObject(hbm);
                Native.DeleteDC(mem);
                Native.ReleaseDC(IntPtr.Zero, screen);
            }
        }

        // So para teste/diagnostico: salva como PNG (sobre fundo xadrez) o que a bolinha mostra.
        public void SaveSnapshot(string path, int zoom)
        {
            byte[] px = RenderPixels();
            int D = Dim;
            using (Bitmap b = new Bitmap(D * zoom, D * zoom, PixelFormat.Format24bppRgb))
            {
                for (int y = 0; y < D * zoom; y++)
                    for (int x = 0; x < D * zoom; x++)
                    {
                        int i = ((y / zoom) * D + (x / zoom)) * 4;
                        int bg = (((x / 8) + (y / 8)) % 2 == 0) ? 255 : 200;
                        // pixel ja vem pre-multiplicado: cor = rgb + bg*(1-a_pixel)
                        double ap = px[i + 3] / 255.0;
                        int r = (int)Math.Min(255, px[i + 2] * alpha + bg * (1 - ap * alpha));
                        int gg = (int)Math.Min(255, px[i + 1] * alpha + bg * (1 - ap * alpha));
                        int bb = (int)Math.Min(255, px[i + 0] * alpha + bg * (1 - ap * alpha));
                        b.SetPixel(x, y, Color.FromArgb(r, gg, bb));
                    }
                b.Save(path, ImageFormat.Png);
            }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Redraw(); }
        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (Visible) Redraw(); }
        protected override void OnPaintBackground(PaintEventArgs e) { if (!layered) base.OnPaintBackground(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (layered) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            DrawContent(g);
        }
    }

    // Contorno que aparece enquanto se arrasta: mostra onde cada bolinha vai ficar.
    class GhostForm : LayeredForm
    {
        bool main;
        public GhostForm(bool isMain) { main = isMain; alpha = 0.9f; }
        protected override bool ClickThrough { get { return true; } }
        protected override void DrawContent(Graphics g)
        {
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(46, 47, 125, 225)))
                g.FillEllipse(fill, 1.5f, 1.5f, S - 3f, S - 3f);
            using (Pen ring = new Pen(Color.FromArgb(255, 47, 125, 225), 2.6f))
                g.DrawEllipse(ring, 1.5f, 1.5f, S - 3f, S - 3f);
            if (main)
                using (SolidBrush dot = new SolidBrush(Color.FromArgb(255, 47, 125, 225)))
                    g.FillEllipse(dot, 17f, 17f, 10f, 10f);
        }
    }

    class MicForm : LayeredForm
    {
        const float IdleAlpha = 0.38f, HoverAlpha = 1.0f;
        bool hover, recording;
        double phase;
        float smooth;
        public Dictation Source;
        public BallForm Pair;
        public event EventHandler RecorderClicked;
        public bool FileMode;                               // gravando audio direto no arquivo
        Rectangle badge = new Rectangle(29, 29, 18, 18);    // bolinha do gravador: metade dentro, metade fora
        protected override int Dim { get { return S + 6; } }
        public event EventHandler Clicked;
        System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer();

        public MicForm()
        {
            anim.Interval = 50;
            anim.Tick += delegate
            {
                phase += 0.22;
                Dictation d = Source;
                float l = d != null ? d.Level : 0f;
                smooth = smooth * 0.7f + l * 0.3f;
                alpha = (float)(0.75 + 0.25 * (0.5 + 0.5 * Math.Sin(phase)));   // pisca
                Redraw();
            };
        }

        public void SetRecording(bool r)
        {
            recording = r;
            if (!r) FileMode = false;
            if (r) anim.Start(); else anim.Stop();
            smooth = 0f;
            SetAlpha((r || hover) ? HoverAlpha : IdleAlpha);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; SetAlpha(HoverAlpha); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; SetAlpha(recording ? HoverAlpha : IdleAlpha); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Pair != null) Pair.PairDown();
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (Pair != null) Pair.PairMove();
            base.OnMouseMove(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            bool dragged = Pair != null && Pair.PairUp();
            if (dragged) return;
            if (badge.Contains(e.Location) && RecorderClicked != null) RecorderClicked(this, EventArgs.Empty);
            else if (Clicked != null) Clicked(this, EventArgs.Empty);
        }

        protected override void DrawContent(Graphics g)
        {
            RectangleF body = new RectangleF(0, 0, S, S);
            Color c1 = recording ? Color.FromArgb(246, 84, 84) : Color.FromArgb(150, 116, 122);   // cinza avermelhado
            Color c2 = recording ? Color.FromArgb(176, 28, 28) : Color.FromArgb(78, 46, 52);
            using (LinearGradientBrush br = new LinearGradientBrush(body, c1, c2, 60f))
                g.FillEllipse(br, body);
            if (recording)
            {
                // anel que pulsa no ritmo e no volume da voz
                double pulse = 0.5 + 0.5 * Math.Sin(phase);
                float r = (float)(11 + 5 * pulse + 6 * smooth);
                using (Pen ring = new Pen(Color.FromArgb(170, 255, 255, 255), 2f))
                    g.DrawEllipse(ring, 22 - r, 22 - r, 2 * r, 2 * r);
            }
            Color ink = Color.FromArgb(245, 247, 247, 247);
            using (SolidBrush fill = new SolidBrush(ink))
            using (GraphicsPath cap = new GraphicsPath())
            using (Pen pen = new Pen(ink, 1.9f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                cap.AddArc(18, 10, 8, 8, 180, 180);
                cap.AddArc(18, 17, 8, 8, 0, 180);
                cap.CloseFigure();
                g.FillPath(fill, cap);
                g.DrawArc(pen, 14, 15, 16, 14, 0, 180);
                g.DrawLine(pen, 22, 29, 22, 33);
                g.DrawLine(pen, 17, 33, 27, 33);
            }
            if (hover || FileMode) DrawBadge(g);
        }

        // Gravador de audio: disco escuro com ponto vermelho (REC); gravando vira vermelho com quadrado branco (parar).
        void DrawBadge(Graphics g)
        {
            float cx = badge.X + badge.Width / 2f, cy = badge.Y + badge.Height / 2f;
            using (SolidBrush b = new SolidBrush(FileMode ? Color.FromArgb(255, 214, 36, 36) : Color.FromArgb(255, 30, 22, 26)))
                g.FillEllipse(b, badge.X, badge.Y, badge.Width, badge.Height);
            using (Pen ring = new Pen(Color.White, 1.5f))
                g.DrawEllipse(ring, badge.X + 0.75f, badge.Y + 0.75f, badge.Width - 1.5f, badge.Height - 1.5f);
            if (FileMode)
                using (SolidBrush w = new SolidBrush(Color.White))
                    g.FillRectangle(w, cx - 3.4f, cy - 3.4f, 6.8f, 6.8f);
            else
                using (SolidBrush r = new SolidBrush(Color.FromArgb(255, 238, 64, 64)))
                    g.FillEllipse(r, cx - 4.6f, cy - 4.6f, 9.2f, 9.2f);
        }
    }

    // ===================== CAMERA VIRTUAL (usa o OBS Studio escondido como motor) =====================
    // Senha do controle do OBS: criada neste computador e guardada na propria configuracao do OBS.
    static class ObsAccess
    {
        public static string ConfigDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "obs-studio\\plugin_config\\obs-websocket"); }
        }
        public static string ConfigFile { get { return Path.Combine(ConfigDir, "config.json"); } }

        public static string ReadPassword()
        {
            try
            {
                if (!File.Exists(ConfigFile)) return "";
                Dictionary<string, object> d = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(ConfigFile, Encoding.UTF8)) as Dictionary<string, object>;
                object o;
                if (d != null && d.TryGetValue("server_password", out o) && o != null) return o.ToString();
            }
            catch (Exception ex) { Log.Write("ObsAccess.ReadPassword: " + ex.Message); }
            return "";
        }

        // Aproveita uma senha forte ja existente (para nao quebrar outros usos do OBS); senao cria uma ao acaso.
        public static string PasswordToUse()
        {
            string p = ReadPassword();
            if (p.Length >= 12) return p;
            byte[] b = new byte[24];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            return Convert.ToBase64String(b).Replace('+', 'A').Replace('/', 'B');
        }

        // Resposta ao desafio do obs-websocket v5.
        public static string Answer(string password, string salt, string challenge)
        {
            using (SHA256 sha = SHA256.Create())
            {
                string secret = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(password + salt)));
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(secret + challenge)));
            }
        }
    }

    // Fala com o OBS pelo protocolo obs-websocket v5 (embutido no OBS 28 ou mais novo).
    class ObsClient
    {
        System.Net.WebSockets.ClientWebSocket ws;
        int reqId;
        readonly JavaScriptSerializer js = new JavaScriptSerializer();

        public bool Connected { get { return ws != null && ws.State == System.Net.WebSockets.WebSocketState.Open; } }

        public string Connect(int port, int timeoutMs)
        {
            try
            {
                Close();
                ws = new System.Net.WebSockets.ClientWebSocket();
                CancellationTokenSource cts = new CancellationTokenSource(timeoutMs);
                ws.ConnectAsync(new Uri("ws://127.0.0.1:" + port), cts.Token).Wait();
                Dictionary<string, object> hello = Receive(timeoutMs);
                if (hello == null || Convert.ToInt32(hello["op"]) != 0) return "resposta inesperada do OBS";
                Dictionary<string, object> hd = hello["d"] as Dictionary<string, object>;
                Dictionary<string, object> auth = hd != null && hd.ContainsKey("authentication") ? hd["authentication"] as Dictionary<string, object> : null;
                // Controle sem senha nao e aceito: qualquer um na mesma rede poderia comandar o OBS.
                if (auth == null) { Close(); return "o controle do OBS está sem senha"; }
                string password = ObsAccess.ReadPassword();
                if (password.Length == 0) { Close(); return "não achei a senha do controle do OBS"; }
                Dictionary<string, object> id = new Dictionary<string, object>();
                id["op"] = 1;
                Dictionary<string, object> idd = new Dictionary<string, object>();
                idd["rpcVersion"] = 1;
                idd["authentication"] = ObsAccess.Answer(password, Convert.ToString(auth["salt"]), Convert.ToString(auth["challenge"]));
                id["d"] = idd;
                Send(id);
                Dictionary<string, object> ok = Receive(timeoutMs);
                if (ok == null || Convert.ToInt32(ok["op"]) != 2) { Close(); return "o OBS recusou a senha"; }
                return null;
            }
            catch (Exception ex)
            {
                Close();
                Exception e = ex is AggregateException && ex.InnerException != null ? ex.InnerException : ex;
                return e.Message;
            }
        }

        public void Close()
        {
            try { if (ws != null) ws.Dispose(); } catch { }
            ws = null;
        }

        void Send(Dictionary<string, object> msg)
        {
            byte[] b = Encoding.UTF8.GetBytes(js.Serialize(msg));
            ws.SendAsync(new ArraySegment<byte>(b), System.Net.WebSockets.WebSocketMessageType.Text, true, CancellationToken.None).Wait();
        }

        Dictionary<string, object> Receive(int timeoutMs)
        {
            CancellationTokenSource cts = new CancellationTokenSource(timeoutMs);
            byte[] buf = new byte[16384];
            MemoryStream ms = new MemoryStream();
            while (true)
            {
                System.Net.WebSockets.WebSocketReceiveResult r = ws.ReceiveAsync(new ArraySegment<byte>(buf), cts.Token).Result;
                if (r.MessageType == System.Net.WebSockets.WebSocketMessageType.Close) throw new Exception("o OBS fechou a conexão");
                ms.Write(buf, 0, r.Count);
                if (r.EndOfMessage) break;
            }
            return js.DeserializeObject(Encoding.UTF8.GetString(ms.ToArray())) as Dictionary<string, object>;
        }

        // Retorna null se deu certo, ou o motivo do erro. 'resp' recebe responseData (pode ser null).
        public string Request(string type, Dictionary<string, object> data, out Dictionary<string, object> resp)
        {
            resp = null;
            if (!Connected) return "sem conexão com o OBS";
            try
            {
                string rid = "pv" + (++reqId);
                Dictionary<string, object> m = new Dictionary<string, object>();
                m["op"] = 6;
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["requestType"] = type;
                d["requestId"] = rid;
                if (data != null) d["requestData"] = data;
                m["d"] = d;
                Send(m);
                for (int i = 0; i < 200; i++)
                {
                    Dictionary<string, object> r = Receive(20000);
                    if (r == null || Convert.ToInt32(r["op"]) != 7) continue;       // ignora eventos
                    Dictionary<string, object> rd = r["d"] as Dictionary<string, object>;
                    if (rd == null || !string.Equals(Convert.ToString(rd["requestId"]), rid)) continue;
                    Dictionary<string, object> st = rd["requestStatus"] as Dictionary<string, object>;
                    bool okk = st != null && st.ContainsKey("result") && st["result"] is bool && (bool)st["result"];
                    if (rd.ContainsKey("responseData")) resp = rd["responseData"] as Dictionary<string, object>;
                    if (okk) return null;
                    string com = st != null && st.ContainsKey("comment") && st["comment"] != null ? Convert.ToString(st["comment"]) : "";
                    return type + " falhou" + (com.Length > 0 ? ": " + com : "");
                }
                return type + ": sem resposta";
            }
            catch (Exception ex)
            {
                Exception e = ex is AggregateException && ex.InnerException != null ? ex.InnerException : ex;
                Log.Write("OBS " + type + ": " + e.Message);
                return type + ": " + e.Message;
            }
        }

        public static Dictionary<string, object> D(params object[] kv)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[Convert.ToString(kv[i])] = kv[i + 1];
            return d;
        }
    }

    // Prepara o OBS (cenas, transicao suave, camera virtual) e executa as acoes das bolinhas.
    class ObsController
    {
        public const string SceneCam = "PrintVoz Webcam", SceneVid = "PrintVoz Gravado", InCam = "PV Webcam", InVid = "PV Gravado";
        public static string VideosDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "PrintVoz"); }
        }

        readonly object lk = new object();
        readonly ObsClient c = new ObsClient();
        bool ready;
        public string Step = "";
        public int Port = 4455;

        public static string FindObsExe()
        {
            string[] roots = new string[] {
                Environment.GetEnvironmentVariable("ProgramW6432"), Environment.GetEnvironmentVariable("ProgramFiles"),
                Environment.GetEnvironmentVariable("ProgramFiles(x86)") };
            foreach (string r in roots)
            {
                if (string.IsNullOrEmpty(r)) continue;
                string p = Path.Combine(r, "obs-studio\\bin\\64bit\\obs64.exe");
                if (File.Exists(p)) return p;
            }
            return null;
        }
        public static bool Installed() { return FindObsExe() != null; }

        static bool ObsRunning()
        {
            try { return Process.GetProcessesByName("obs64").Length > 0; } catch { return false; }
        }

        // Liga o servidor WebSocket do OBS (so com o OBS fechado) e abre o OBS escondido, com a camera virtual.
        string LaunchObs()
        {
            string exe = FindObsExe();
            if (exe == null) return "não encontrei o OBS Studio neste computador. Instale em obsproject.com (é grátis).";
            try
            {
                Directory.CreateDirectory(ObsAccess.ConfigDir);
                string cf = ObsAccess.ConfigFile;
                if (File.Exists(cf) && !File.Exists(cf + ".antes-do-printvoz")) File.Copy(cf, cf + ".antes-do-printvoz");
                Dictionary<string, object> ws = ObsClient.D("alerts_enabled", false, "auth_required", true, "first_load", false,
                    "server_enabled", true, "server_password", ObsAccess.PasswordToUse(), "server_port", Port);
                File.WriteAllText(cf, new JavaScriptSerializer().Serialize(ws), new UTF8Encoding(false));
                ProcessStartInfo psi = new ProcessStartInfo(exe, "--startvirtualcam --minimize-to-tray --disable-shutdown-check");
                psi.WorkingDirectory = Path.GetDirectoryName(exe);
                psi.UseShellExecute = false;
                Process.Start(psi);
                return null;
            }
            catch (Exception ex) { return "não consegui abrir o OBS: " + ex.Message; }
        }

        string R(string type, Dictionary<string, object> data, out Dictionary<string, object> resp)
        {
            Step = type;
            resp = null;
            string err = null;
            // O OBS responde "not ready" enquanto ainda esta abrindo: espera e tenta de novo (ate ~45 s).
            for (int i = 0; i < 45; i++)
            {
                err = c.Request(type, data, out resp);
                if (err == null || err.IndexOf("not ready", StringComparison.OrdinalIgnoreCase) < 0) return err;
                Thread.Sleep(1000);
            }
            return err;
        }

        // Garante conexao + cenas prontas. Retorna null se esta tudo certo.
        public string EnsureReady()
        {
            lock (lk)
            {
                if (ready && c.Connected) return null;
                ready = false;
                string err = c.Connect(Port, 2500);
                if (err != null)
                {
                    if (ObsRunning())
                        return "o OBS está aberto, mas o PrintVoz não conseguiu entrar nele com senha (" + err + "). Feche o OBS por completo (inclusive na bandeja) e clique de novo: o PrintVoz o reabre já protegido.";
                    string le = LaunchObs();
                    if (le != null) return le;
                    err = "o OBS demorou para abrir";
                    for (int i = 0; i < 30 && err != null; i++)
                    {
                        Thread.Sleep(1000);
                        err = c.Connect(Port, 2500);
                    }
                    if (err != null) return "não consegui falar com o OBS (" + err + ")";
                }
                err = Setup();
                if (err != null) return err;
                ready = true;
                return null;
            }
        }

        static List<object> Arr(Dictionary<string, object> resp, string key)
        {
            List<object> l = new List<object>();
            object o;
            if (resp != null && resp.TryGetValue(key, out o) && o is System.Collections.IEnumerable && !(o is string))
                foreach (object x in (System.Collections.IEnumerable)o) l.Add(x);
            return l;
        }
        static string Field(object item, string key)
        {
            Dictionary<string, object> d = item as Dictionary<string, object>;
            object o; if (d != null && d.TryGetValue(key, out o) && o != null) return Convert.ToString(o);
            return "";
        }

        public string VideoFile = "";

        string Setup()
        {
            Dictionary<string, object> resp; string err;
            err = R("GetVideoSettings", null, out resp); if (err != null) return err;
            double W = 1280, H = 720;
            try { W = Convert.ToDouble(resp["baseWidth"]); H = Convert.ToDouble(resp["baseHeight"]); } catch { }

            err = R("GetSceneList", null, out resp); if (err != null) return err;
            bool hasCam = false, hasVid = false;
            foreach (object s in Arr(resp, "scenes")) { string n = Field(s, "sceneName"); if (n == SceneCam) hasCam = true; if (n == SceneVid) hasVid = true; }
            err = R("GetInputList", null, out resp); if (err != null) return err;
            bool inCam = false, inVid = false;
            foreach (object s in Arr(resp, "inputs")) { string n = Field(s, "inputName"); if (n == InCam) inCam = true; if (n == InVid) inVid = true; }

            if (!hasCam) { err = R("CreateScene", ObsClient.D("sceneName", SceneCam), out resp); if (err != null) return err; }
            if (!hasVid) { err = R("CreateScene", ObsClient.D("sceneName", SceneVid), out resp); if (err != null) return err; }
            if (!inCam)
            {
                err = R("CreateInput", ObsClient.D("sceneName", SceneCam, "inputName", InCam, "inputKind", "dshow_input", "inputSettings", new Dictionary<string, object>(), "sceneItemEnabled", true), out resp);
                if (err != null) return err;
                err = R("GetInputPropertiesListPropertyItems", ObsClient.D("inputName", InCam, "propertyName", "video_device_id"), out resp);
                if (err == null)
                {
                    string pick = null;
                    foreach (object it in Arr(resp, "propertyItems"))
                    {
                        string name = Field(it, "itemName");
                        string low = name.ToLowerInvariant();
                        if (low.Contains("obs") || low.Contains("virtual") || low.Contains("softcam")) continue;
                        pick = Field(it, "itemValue");
                        break;
                    }
                    if (pick != null)
                        R("SetInputSettings", ObsClient.D("inputName", InCam, "inputSettings", ObsClient.D("video_device_id", pick), "overlay", true), out resp);
                    else Log.Write("OBS: nenhuma webcam encontrada na lista");
                }
                Fit(SceneCam, InCam, W, H);
            }
            if (!inVid)
            {
                Dictionary<string, object> st = ObsClient.D("looping", true, "close_when_inactive", false, "restart_on_activate", true, "is_local_file", true);
                if (VideoFile.Length > 0) st["local_file"] = VideoFile;
                err = R("CreateInput", ObsClient.D("sceneName", SceneVid, "inputName", InVid, "inputKind", "ffmpeg_source", "inputSettings", st, "sceneItemEnabled", true), out resp);
                if (err != null) return err;
                Fit(SceneVid, InVid, W, H);
            }

            // transicao suave (nome varia com o idioma do OBS: procura pelo tipo "fade")
            err = R("GetSceneTransitionList", null, out resp);
            if (err == null)
            {
                foreach (object t in Arr(resp, "transitions"))
                    if (Field(t, "transitionKind") == "fade_transition")
                    {
                        R("SetCurrentSceneTransition", ObsClient.D("transitionName", Field(t, "transitionName")), out resp);
                        break;
                    }
                R("SetCurrentSceneTransitionDuration", ObsClient.D("transitionDuration", 700), out resp);
            }
            // gravacoes vao para Videos\PrintVoz
            try
            {
                Directory.CreateDirectory(VideosDir);
                R("SetProfileParameter", ObsClient.D("parameterCategory", "SimpleOutput", "parameterName", "FilePath", "parameterValue", VideosDir), out resp);
                R("SetProfileParameter", ObsClient.D("parameterCategory", "AdvOut", "parameterName", "RecFilePath", "parameterValue", VideosDir), out resp);
            }
            catch { }
            // camera virtual ligada; por regra, comeca na webcam real
            err = R("GetVirtualCamStatus", null, out resp);
            bool active = false;
            try { active = resp != null && (bool)resp["outputActive"]; } catch { }
            if (!active) R("StartVirtualCam", null, out resp);
            err = R("SetCurrentProgramScene", ObsClient.D("sceneName", SceneCam), out resp);
            return err;
        }

        void Fit(string scene, string source, double W, double H)
        {
            Dictionary<string, object> resp;
            if (R("GetSceneItemId", ObsClient.D("sceneName", scene, "sourceName", source), out resp) != null || resp == null) return;
            R("SetSceneItemTransform", ObsClient.D("sceneName", scene, "sceneItemId", resp["sceneItemId"],
                "sceneItemTransform", ObsClient.D("positionX", 0.0, "positionY", 0.0, "boundsType", "OBS_BOUNDS_SCALE_INNER", "boundsWidth", W, "boundsHeight", H, "boundsAlignment", 0)), out resp);
        }

        public string ShowScene(string scene)
        {
            lock (lk)
            {
                string err = EnsureReady(); if (err != null) return err;
                Dictionary<string, object> resp;
                err = R("GetVirtualCamStatus", null, out resp);
                bool active = false;
                try { active = resp != null && (bool)resp["outputActive"]; } catch { }
                if (!active) { err = R("StartVirtualCam", null, out resp); if (err != null) return err; }   // religa se estava desligada
                return R("SetCurrentProgramScene", ObsClient.D("sceneName", scene), out resp);
            }
        }

        // Desliga a camera virtual (os programas de reuniao deixam de receber imagem).
        // Fecha o OBS Studio (e com ele a camera virtual).
        public string Quit()
        {
            lock (lk)
            {
                try
                {
                    if (ready && c.Connected)
                    {
                        Dictionary<string, object> r;
                        c.Request("StopVirtualCam", null, out r);
                        // O OBS desliga a camera aos poucos: fechar antes disso faz aparecer a pergunta "Saidas ativas".
                        for (int i = 0; i < 25; i++)
                        {
                            if (c.Request("GetVirtualCamStatus", null, out r) != null || r == null || !(r["outputActive"] is bool) || !(bool)r["outputActive"]) break;
                            Thread.Sleep(200);
                        }
                        Thread.Sleep(600);
                    }
                }
                catch (Exception ex) { Log.Write("OBS Quit: " + ex.Message); }
                try { c.Close(); } catch { }
                ready = false;
                // Pede ao OBS para fechar. Nunca forca: forcar estraga gravacao e faz o OBS travar numa pergunta na abertura seguinte.
                try { foreach (Process p in Process.GetProcessesByName("obs64")) { try { Native.AskToClose(p.Id, "OBS "); } catch { } } } catch { }
                DateTime end = DateTime.Now.AddSeconds(10);
                while (DateTime.Now < end && ObsRunning()) Thread.Sleep(250);
                if (ObsRunning()) return "o OBS não fechou. Veja o ícone dele ao lado do relógio: ele pode estar pedindo uma confirmação.";
                return null;
            }
        }

        public string StopCam()
        {
            lock (lk)
            {
                if (!ready || !c.Connected) return null;     // OBS nem esta ligado: nada a desligar
                Dictionary<string, object> resp;
                return R("StopVirtualCam", null, out resp);
            }
        }

        public string SetVideo(string path)
        {
            lock (lk)
            {
                VideoFile = path;
                string err = EnsureReady(); if (err != null) return err;
                Dictionary<string, object> resp;
                err = R("SetInputSettings", ObsClient.D("inputName", InVid, "inputSettings",
                    ObsClient.D("local_file", path, "is_local_file", true, "looping", true, "close_when_inactive", false, "restart_on_activate", true), "overlay", true), out resp);
                if (err != null) return err;
                R("TriggerMediaInputAction", ObsClient.D("inputName", InVid, "mediaAction", "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_RESTART"), out resp);
                return null;
            }
        }

        // Grava a webcam: garante a cena da webcam no ar e comeca a gravar.
        public string StartRecord()
        {
            lock (lk)
            {
                string err = EnsureReady(); if (err != null) return err;
                Dictionary<string, object> resp;
                err = R("SetCurrentProgramScene", ObsClient.D("sceneName", SceneCam), out resp); if (err != null) return err;
                Thread.Sleep(900);                                  // deixa a transicao terminar
                return R("StartRecord", null, out resp);
            }
        }

        public string StopRecord(out string path)
        {
            lock (lk)
            {
                path = null;
                Dictionary<string, object> resp;
                string err = R("StopRecord", null, out resp);
                if (err == null && resp != null && resp.ContainsKey("outputPath")) path = Convert.ToString(resp["outputPath"]);
                return err;
            }
        }
    }

    // Bolinhas da camera virtual: "webcam ao vivo" e "video gravado". Cada uma tem uma bolinha pequena (gravar / escolher video).
    class ObsBall : LayeredForm
    {
        const float IdleAlpha = 0.38f, HoverAlpha = 1.0f;
        readonly bool isCam;
        bool hover, active, recording;
        double phase;
        public BallForm Pair;
        public event EventHandler Clicked, BadgeClicked;
        Rectangle badge = new Rectangle(29, 29, 18, 18);
        System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer();

        public ObsBall(bool camera)
        {
            isCam = camera;
            anim.Interval = 60;
            anim.Tick += delegate { phase += 0.25; alpha = (float)(0.75 + 0.25 * (0.5 + 0.5 * Math.Sin(phase))); Redraw(); };
        }
        protected override int Dim { get { return S + 6; } }

        // active = esta e a imagem que sai na camera virtual agora
        public bool IsActive { get { return active; } }
        public void SetActive(bool a) { active = a; SetAlpha(hover || active || recording ? HoverAlpha : IdleAlpha); }
        public void SetRecording(bool r)
        {
            recording = r;
            if (r) anim.Start(); else anim.Stop();
            SetAlpha(hover || active || recording ? HoverAlpha : IdleAlpha);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; SetAlpha(HoverAlpha); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; SetAlpha(active || recording ? HoverAlpha : IdleAlpha); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left && Pair != null) Pair.PairDown(); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (Pair != null) Pair.PairMove(); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            if (Pair != null && Pair.PairUp()) return;
            if (badge.Contains(e.Location) && BadgeClicked != null) BadgeClicked(this, EventArgs.Empty);
            else if (Clicked != null) Clicked(this, EventArgs.Empty);
        }

        protected override void DrawContent(Graphics g)
        {
            RectangleF body = new RectangleF(0, 0, S, S);
            Color c1 = isCam ? Color.FromArgb(108, 128, 156) : Color.FromArgb(128, 118, 150);
            Color c2 = isCam ? Color.FromArgb(46, 62, 86) : Color.FromArgb(66, 52, 90);
            using (LinearGradientBrush br = new LinearGradientBrush(body, c1, c2, 60f))
                g.FillEllipse(br, body);
            if (active)
                using (Pen ring = new Pen(Color.FromArgb(255, 70, 210, 120), 2.6f))
                    g.DrawEllipse(ring, 1.3f, 1.3f, S - 2.6f, S - 2.6f);           // anel verde = esta no ar
            Color ink = Color.FromArgb(245, 247, 247, 247);
            using (SolidBrush fill = new SolidBrush(ink))
            using (Pen pen = new Pen(ink, 1.9f))
            {
                pen.LineJoin = LineJoin.Round;
                if (isCam)
                {
                    // camera: corpo, lente e salienciazinha em cima
                    using (GraphicsPath gp = RoundRect(11, 15, 22, 15, 3.5f)) g.FillPath(fill, gp);
                    g.FillRectangle(fill, 17, 12.5f, 10, 4);
                    using (SolidBrush lens = new SolidBrush(Color.FromArgb(255, 48, 62, 86))) g.FillEllipse(lens, 17.2f, 17.4f, 9.6f, 9.6f);
                    g.FillEllipse(fill, 19.4f, 19.6f, 5.2f, 5.2f);
                }
                else
                {
                    // video: tela com triangulo de "play"
                    using (GraphicsPath gp = RoundRect(10, 13, 24, 18, 3.5f)) g.FillPath(fill, gp);
                    using (SolidBrush tri = new SolidBrush(Color.FromArgb(255, 66, 52, 90)))
                        g.FillPolygon(tri, new PointF[] { new PointF(19, 17.5f), new PointF(19, 26.5f), new PointF(27, 22) });
                }
            }
            if (hover || recording) DrawBadge(g);
        }

        static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
        {
            GraphicsPath p = new GraphicsPath();
            p.AddArc(x, y, 2 * r, 2 * r, 180, 90);
            p.AddArc(x + w - 2 * r, y, 2 * r, 2 * r, 270, 90);
            p.AddArc(x + w - 2 * r, y + h - 2 * r, 2 * r, 2 * r, 0, 90);
            p.AddArc(x, y + h - 2 * r, 2 * r, 2 * r, 90, 90);
            p.CloseFigure();
            return p;
        }

        void DrawBadge(Graphics g)
        {
            float cx = badge.X + badge.Width / 2f, cy = badge.Y + badge.Height / 2f;
            bool rec = isCam && recording;
            using (SolidBrush b = new SolidBrush(rec ? Color.FromArgb(255, 214, 36, 36) : Color.FromArgb(255, 30, 22, 26)))
                g.FillEllipse(b, badge.X, badge.Y, badge.Width, badge.Height);
            using (Pen ring = new Pen(Color.White, 1.5f))
                g.DrawEllipse(ring, badge.X + 0.75f, badge.Y + 0.75f, badge.Width - 1.5f, badge.Height - 1.5f);
            if (rec)
                g.FillRectangle(Brushes.White, cx - 3.4f, cy - 3.4f, 6.8f, 6.8f);                 // parar
            else if (isCam)
                using (SolidBrush r = new SolidBrush(Color.FromArgb(255, 238, 64, 64))) g.FillEllipse(r, cx - 4.6f, cy - 4.6f, 9.2f, 9.2f);   // REC
            else
            {
                // pasta (escolher outro video)
                using (SolidBrush f = new SolidBrush(Color.FromArgb(255, 250, 210, 90)))
                {
                    g.FillRectangle(f, cx - 5f, cy - 2.6f, 10f, 6.4f);
                    g.FillRectangle(f, cx - 5f, cy - 4.2f, 4.2f, 2.2f);
                }
            }
        }
    }

    // Aviso pequeno ao lado da bolinha (nao rouba o foco).
    class ToastForm : Form
    {
        Label lbl = new Label();
        System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        string path;
        Form anchor;

        public ToastForm(Form anchorForm)
        {
            anchor = anchorForm;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(18, 26, 36);
            Opacity = 0.95;
            lbl.AutoSize = false;
            lbl.ForeColor = Color.White;
            lbl.Font = new Font("Segoe UI", 9f);
            lbl.Location = new Point(12, 9);
            Controls.Add(lbl);
            timer.Tick += delegate { timer.Stop(); Hide(); };
            Click += OpenFolder;
            lbl.Click += OpenFolder;
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        void OpenFolder(object s, EventArgs e)
        {
            if (path != null && File.Exists(path))
            {
                try { Process.Start("explorer.exe", "/select,\"" + path + "\""); } catch { }
            }
            Hide();
        }

        public void ShowText(string text, string filePath, int ms)
        {
            path = filePath;
            lbl.Text = text;
            Size pref = lbl.GetPreferredSize(new Size(400, 0));
            lbl.Size = new Size(Math.Min(pref.Width, 400), pref.Height);
            ClientSize = new Size(lbl.Width + 24, lbl.Height + 18);

            Rectangle b = anchor.Bounds;
            Rectangle wa = Screen.FromRectangle(b).WorkingArea;
            bool right = (b.Left + b.Width / 2) > (wa.Left + wa.Width / 2);
            bool bottom = (b.Top + b.Height / 2) > (wa.Top + wa.Height / 2);
            int x = right ? b.Right - Width : b.Left;
            int y = bottom ? b.Top - Height - 8 : b.Bottom + 8;
            if (x < wa.Left) x = wa.Left;
            if (x + Width > wa.Right) x = wa.Right - Width;
            if (y < wa.Top) y = wa.Top;
            if (y + Height > wa.Bottom) y = wa.Bottom - Height;
            Location = new Point(x, y);

            Visible = true;
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            timer.Stop();
            if (ms > 0) { timer.Interval = ms; timer.Start(); }
        }
    }

    // Tela congelada para escolher o recorte.
    class SelectionForm : Form
    {
        Bitmap shot;
        Point start, cur;
        bool dragging;
        public Rectangle Result = Rectangle.Empty;

        public static Rectangle Pick(Bitmap shot, Rectangle virtualScreen)
        {
            using (SelectionForm f = new SelectionForm(shot, virtualScreen))
            {
                f.ShowDialog();
                return f.Result;
            }
        }

        SelectionForm(Bitmap s, Rectangle vs)
        {
            shot = s;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = vs;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
            KeyPreview = true;
        }

        Rectangle Current()
        {
            if (!dragging) return Rectangle.Empty;
            int x = Math.Min(start.X, cur.X), y = Math.Min(start.Y, cur.Y);
            return new Rectangle(x, y, Math.Abs(start.X - cur.X), Math.Abs(start.Y - cur.Y));
        }

        protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Close();
            base.OnKeyDown(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { Close(); return; }
            if (e.Button == MouseButtons.Left) { start = cur = e.Location; dragging = true; Invalidate(); }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging)
            {
                Rectangle old = Current();
                cur = e.Location;
                Rectangle now = Current();
                Rectangle u = Rectangle.Union(old, now);
                u.Inflate(60, 60);
                Invalidate(u);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (dragging && e.Button == MouseButtons.Left)
            {
                cur = e.Location;
                Rectangle r = Rectangle.Intersect(Current(), new Rectangle(0, 0, shot.Width, shot.Height));
                dragging = false;
                if (r.Width > 3 && r.Height > 3) { Result = r; Close(); }
                else Invalidate();
            }
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImage(shot, 0, 0, shot.Width, shot.Height);
            Rectangle sel = Current();
            using (SolidBrush dim = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
            {
                if (sel.Width > 0 && sel.Height > 0)
                {
                    g.FillRectangle(dim, 0, 0, Width, sel.Top);
                    g.FillRectangle(dim, 0, sel.Bottom, Width, Height - sel.Bottom);
                    g.FillRectangle(dim, 0, sel.Top, sel.Left, sel.Height);
                    g.FillRectangle(dim, sel.Right, sel.Top, Width - sel.Right, sel.Height);
                    using (Pen p = new Pen(Color.FromArgb(47, 125, 225), 2f)) g.DrawRectangle(p, sel);
                    string dims = sel.Width + " x " + sel.Height;
                    using (Font f = new Font("Segoe UI", 9f))
                    using (SolidBrush bg = new SolidBrush(Color.FromArgb(220, 15, 24, 34)))
                    {
                        SizeF sz = g.MeasureString(dims, f);
                        float ty = sel.Top - sz.Height - 4;
                        if (ty < 0) ty = sel.Top + 4;
                        g.FillRectangle(bg, sel.Left, ty, sz.Width + 6, sz.Height);
                        g.DrawString(dims, f, Brushes.White, sel.Left + 3, ty);
                    }
                }
                else
                {
                    g.FillRectangle(dim, ClientRectangle);
                    using (Font f = new Font("Segoe UI", 11f))
                    {
                        g.DrawString("Arraste para escolher a área do print.  Esc ou botão direito cancela.", f, Brushes.White, 24, 24);
                    }
                }
            }
        }
    }

    class SettingsForm : Form
    {
        Config cfg;
        public bool QuitRequested;
        TextBox txtFolder, txtKey, txtGroq;
        RadioButton rFull, rCrop, rAuto, rAsk;
        CheckBox chkAI, chkStart, chkMic, chkObs;
        ComboBox cmbHot, cmbHot2;
        NumericUpDown numNext, numIdle;

        T Put<T>(T c, int x, int y, int w, int h) where T : Control
        {
            c.SetBounds(x, y, w, h);
            Controls.Add(c);
            return c;
        }

        ComboBox MakeKeyBox(int y, string current)
        {
            ComboBox cb = Put(new ComboBox(), 290, y, 138, 24);
            cb.DropDownStyle = ComboBoxStyle.DropDownList;
            cb.Items.AddRange(HotKeys.Names());
            int i = cb.Items.IndexOf(current);
            cb.SelectedIndex = i >= 0 ? i : 0;
            return cb;
        }

        public SettingsForm(Config c)
        {
            cfg = c;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9f);
            Text = "PrintVoz - Configurações";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(440, 684);

            Label l1 = Put(new Label(), 12, 12, 416, 18);
            l1.Text = "Pasta onde os prints são salvos";
            txtFolder = Put(new TextBox(), 12, 32, 300, 24);
            txtFolder.Text = cfg.Folder;
            txtFolder.ReadOnly = true; // a pasta se escolhe no botao, nao se digita
            txtFolder.BackColor = SystemColors.Window;
            Button btnBrowse = Put(new Button(), 320, 30, 108, 26);
            btnBrowse.Text = "Escolher...";
            btnBrowse.Click += delegate
            {
                using (FolderBrowserDialog d = new FolderBrowserDialog())
                {
                    d.SelectedPath = txtFolder.Text;
                    d.Description = "Escolha a pasta dos prints";
                    if (d.ShowDialog(this) == DialogResult.OK) txtFolder.Text = d.SelectedPath;
                }
            };

            GroupBox g1 = Put(new GroupBox(), 12, 68, 416, 74);
            g1.Text = "Ao clicar na bolinha";
            rFull = new RadioButton(); rFull.Text = "Tirar print da tela toda"; rFull.SetBounds(14, 22, 380, 22); g1.Controls.Add(rFull);
            rCrop = new RadioButton(); rCrop.Text = "Me deixar escolher o recorte"; rCrop.SetBounds(14, 45, 380, 22); g1.Controls.Add(rCrop);
            rFull.Checked = !cfg.CropMode; rCrop.Checked = cfg.CropMode;

            GroupBox g2 = Put(new GroupBox(), 12, 150, 416, 74);
            g2.Text = "Ao salvar";
            rAuto = new RadioButton(); rAuto.Text = "Salvar direto na pasta"; rAuto.SetBounds(14, 22, 380, 22); g2.Controls.Add(rAuto);
            rAsk = new RadioButton(); rAsk.Text = "Perguntar onde salvar toda vez"; rAsk.SetBounds(14, 45, 380, 22); g2.Controls.Add(rAsk);
            rAuto.Checked = !cfg.AskBeforeSave; rAsk.Checked = cfg.AskBeforeSave;

            Label lHot = Put(new Label(), 12, 238, 270, 20);
            lHot.Text = "Tecla de atalho do print";
            cmbHot = MakeKeyBox(234, cfg.HotKey);

            Label lHot2 = Put(new Label(), 12, 266, 270, 20);
            lHot2.Text = "Tecla de atalho do ditado (microfone)";
            cmbHot2 = MakeKeyBox(262, cfg.HotKey2);

            chkAI = Put(new CheckBox(), 12, 298, 416, 22);
            chkAI.Text = "Descrever o print automaticamente (o print é enviado à Anthropic)";
            chkAI.Checked = cfg.UseAI;

            Label l2 = Put(new Label(), 12, 326, 310, 18);
            l2.Text = "Chave da Anthropic (descrição do print)";
            LinkLabel lnk = Put(new LinkLabel(), 328, 326, 100, 18);
            lnk.Text = "Pegar chave";
            lnk.Click += delegate { try { Process.Start("https://console.anthropic.com/settings/keys"); } catch { } };
            txtKey = Put(new TextBox(), 12, 346, 416, 24);
            txtKey.UseSystemPasswordChar = true;
            txtKey.Text = cfg.StoredKey();

            Label l4 = Put(new Label(), 12, 380, 310, 18);
            l4.Text = "Chave do Groq (ditado por voz, grátis)";
            LinkLabel lnk2 = Put(new LinkLabel(), 328, 380, 100, 18);
            lnk2.Text = "Pegar chave";
            lnk2.Click += delegate { try { Process.Start("https://console.groq.com/keys"); } catch { } };
            txtGroq = Put(new TextBox(), 12, 400, 416, 24);
            txtGroq.UseSystemPasswordChar = true;
            txtGroq.Text = cfg.StoredGroqKey();

            Label l3 = Put(new Label(), 12, 440, 120, 20);
            l3.Text = "Próximo número";
            numNext = Put(new NumericUpDown(), 138, 436, 100, 24);
            numNext.Minimum = 1; numNext.Maximum = 999999;
            numNext.Value = Math.Max(1, Math.Min(999999, cfg.NextNumber));

            chkMic = Put(new CheckBox(), 12, 472, 416, 22);
            chkMic.Text = "Mostrar a bolinha do microfone (ditado)";
            chkMic.Checked = cfg.ShowMic;

            chkStart = Put(new CheckBox(), 12, 498, 416, 22);
            chkStart.Text = "Abrir a bolinha junto com o Windows";
            chkStart.Checked = Startup.IsOn();

            chkObs = Put(new CheckBox(), 12, 524, 416, 22);
            chkObs.Text = "Mostrar as bolinhas da câmera virtual (precisa do OBS Studio)";
            chkObs.Checked = cfg.ShowObs;

            Label lIdle = Put(new Label(), 12, 556, 336, 20);
            lIdle.Text = "Parar o ditado após X s sem falar (0 = nunca)";
            numIdle = Put(new NumericUpDown(), 352, 552, 76, 24);
            numIdle.Minimum = 0; numIdle.Maximum = 600;
            numIdle.Value = Math.Max(0, Math.Min(600, cfg.IdleStopSeconds));

            Button btnDesk = Put(new Button(), 12, 588, 416, 28);
            btnDesk.Text = "Criar atalho na Área de Trabalho (opcional)";
            btnDesk.Click += delegate
            {
                btnDesk.Text = Startup.CreateDesktopShortcut() ? "Atalho criado na Área de Trabalho ✓" : "Não consegui criar o atalho";
            };

            Button btnQuit = Put(new Button(), 12, 636, 140, 34);
            btnQuit.Text = "Fechar o programa";
            btnQuit.Click += delegate { QuitRequested = true; DialogResult = DialogResult.Cancel; Close(); };

            Button btnCancel = Put(new Button(), 226, 636, 96, 34);
            btnCancel.Text = "Cancelar";
            btnCancel.DialogResult = DialogResult.Cancel;

            Button btnSave = Put(new Button(), 328, 636, 100, 34);
            btnSave.Text = "Salvar";
            btnSave.UseVisualStyleBackColor = false;
            btnSave.FlatStyle = FlatStyle.Flat;
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.BackColor = Color.FromArgb(37, 99, 205);
            btnSave.ForeColor = Color.White;
            btnSave.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            btnSave.Click += delegate { Apply(); DialogResult = DialogResult.OK; Close(); };

            AcceptButton = btnSave;
            CancelButton = btnCancel;
            ActiveControl = btnSave;
        }

        void Apply()
        {
            string f = txtFolder.Text.Trim();
            if (f.Length > 0) cfg.Folder = f;
            cfg.CropMode = rCrop.Checked;
            cfg.AskBeforeSave = rAsk.Checked;
            cfg.UseAI = chkAI.Checked;
            cfg.HotKey = Convert.ToString(cmbHot.SelectedItem);
            cfg.HotKey2 = Convert.ToString(cmbHot2.SelectedItem);
            cfg.ShowMic = chkMic.Checked;
            cfg.ShowObs = chkObs.Checked;
            cfg.SetKey(txtKey.Text);
            cfg.SetGroqKey(txtGroq.Text);
            cfg.NextNumber = (int)numNext.Value;
            cfg.IdleStopSeconds = (int)numIdle.Value;
            cfg.Save();
            if (chkStart.Checked != Startup.IsOn()) Startup.Set(chkStart.Checked);
        }
    }

    // Setinha discreta: recolhe/abre as bolinhas de baixo. dir: 0 cima, 1 baixo, 2 esquerda, 3 direita (para onde aponta).
    class ArrowForm : LayeredForm
    {
        const float IdleAlpha = 0.45f, HoverAlpha = 1.0f;
        int dir;
        bool hover;
        public event EventHandler Clicked;
        public ArrowForm() { if (Environment.OSVersion.Platform != PlatformID.Win32NT) { BackColor = Color.FromArgb(70, 72, 80); } }
        protected override int Dim { get { return 24; } }
        protected override bool RoundShape { get { return false; } }
        public void SetDir(int d) { if (d != dir) { dir = d; Redraw(); } }
        protected override void OnMouseEnter(EventArgs e) { hover = true; SetAlpha(HoverAlpha); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; SetAlpha(IdleAlpha); base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location) && Clicked != null) Clicked(this, EventArgs.Empty);
        }
        protected override void DrawContent(Graphics g)
        {
            bool vert = dir < 2;
            float w = vert ? 22f : 14f, h = vert ? 14f : 22f;
            RectangleF r = new RectangleF((24f - w) / 2f, (24f - h) / 2f, w, h);
            float rad = Math.Min(w, h);
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddArc(r.X, r.Y, rad, rad, 180, 90); gp.AddArc(r.Right - rad, r.Y, rad, rad, 270, 90);
                gp.AddArc(r.Right - rad, r.Bottom - rad, rad, rad, 0, 90); gp.AddArc(r.X, r.Bottom - rad, rad, rad, 90, 90);
                gp.CloseFigure();
                using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 70, 72, 80))) g.FillPath(b, gp);
            }
            float cx = 12f, cy = 12f, a = 3.2f;
            PointF[] pts;
            if (dir == 0) pts = new PointF[] { new PointF(cx - 2 * a, cy + a * .8f), new PointF(cx, cy - a * .8f), new PointF(cx + 2 * a, cy + a * .8f) };
            else if (dir == 1) pts = new PointF[] { new PointF(cx - 2 * a, cy - a * .8f), new PointF(cx, cy + a * .8f), new PointF(cx + 2 * a, cy - a * .8f) };
            else if (dir == 2) pts = new PointF[] { new PointF(cx + a * .8f, cy - 2 * a), new PointF(cx - a * .8f, cy), new PointF(cx + a * .8f, cy + 2 * a) };
            else pts = new PointF[] { new PointF(cx - a * .8f, cy - 2 * a), new PointF(cx + a * .8f, cy), new PointF(cx - a * .8f, cy + 2 * a) };
            using (Pen pen = new Pen(Color.FromArgb(255, 238, 238, 242), 1.9f))
            {
                pen.LineJoin = LineJoin.Round; pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                g.DrawLines(pen, pts);
            }
        }
    }

    // Botao vermelho pequeno: encerra o OBS Studio que ficou escondido.
    class QuitForm : LayeredForm
    {
        const float IdleAlpha = 0.5f, HoverAlpha = 1.0f;
        public event EventHandler Clicked;
        public QuitForm() { if (Environment.OSVersion.Platform != PlatformID.Win32NT) { BackColor = Color.FromArgb(150, 55, 55); } }
        protected override int Dim { get { return 20; } }
        protected override bool RoundShape { get { return false; } }
        protected override void OnMouseEnter(EventArgs e) { SetAlpha(HoverAlpha); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { SetAlpha(IdleAlpha); base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location) && Clicked != null) Clicked(this, EventArgs.Empty);
        }
        protected override void DrawContent(Graphics g)
        {
            using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 160, 52, 52))) g.FillEllipse(b, 1f, 1f, 18f, 18f);
            using (Pen pen = new Pen(Color.FromArgb(255, 255, 255, 255), 1.8f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                g.DrawArc(pen, 5.4f, 5.6f, 9.2f, 9.2f, -55, 290);
                g.DrawLine(pen, 10f, 4.6f, 10f, 10f);
            }
        }
    }

    class BallForm : LayeredForm
    {
        const int CornerGap = 10, PairGap = 6;
        const float IdleAlpha = 0.38f, HoverAlpha = 1.0f;

        Config cfg;
        ToastForm toast;
        MicForm mic;
        GhostForm ghostA;
        GhostForm[] ghostsF = new GhostForm[3];
        ObsBall camBall, vidBall;
        ArrowForm arrow;
        QuitForm quit;
        bool expanded;
        readonly ObsController obs = new ObsController();
        bool camRec;
        System.Windows.Forms.Timer recTimer = new System.Windows.Forms.Timer();
        List<Form> hiddenForCapture = new List<Form>();
        Point[] fStart = new Point[3], planF = new Point[3];
        Dictation dict;
        bool hover, down, dragging, busy, settingsOpen, planVertical;
        Point downScreen, ballStart, planBall;
        Rectangle gearRect = new Rectangle(29, 29, 18, 18);   // metade dentro, metade fora da bolinha: dificil clicar sem querer
        System.Windows.Forms.Timer topTimer = new System.Windows.Forms.Timer();
        ContextMenuStrip menu = new ContextMenuStrip();

        public BallForm(Config c)
        {
            cfg = c;
            toast = new ToastForm(this);
            Program.ErrorHook = delegate(string m) { toast.ShowText("Erro inesperado: " + m, null, 15000); };
            mic = new MicForm();
            mic.Pair = this;
            mic.Clicked += delegate { ToggleDictation(); };
            mic.RecorderClicked += delegate { ToggleRecorder(); };
            ghostA = new GhostForm(true);
            for (int gi = 0; gi < 3; gi++) ghostsF[gi] = new GhostForm(false);
            camBall = new ObsBall(true); camBall.Pair = this;
            vidBall = new ObsBall(false); vidBall.Pair = this;
            camBall.Clicked += delegate { CamClick(); };
            camBall.BadgeClicked += delegate { CamRecToggle(); };
            vidBall.Clicked += delegate { VidClick(); };
            vidBall.BadgeClicked += delegate { VidPick(false); };
            recTimer.Tick += delegate { StopCamRec(); };
            arrow = new ArrowForm();
            arrow.Clicked += delegate { expanded = !expanded; PositionMic(); ApplyVisibility(); };
            quit = new QuitForm();
            quit.Clicked += delegate { QuitObs(); };

            Rectangle vs = SystemInformation.VirtualScreen;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Point p = new Point(wa.Right - S - CornerGap, wa.Bottom - S - CornerGap); // canto inferior direito
            if (cfg.BallX != int.MinValue && cfg.BallY != int.MinValue)
            {
                Rectangle saved = new Rectangle(cfg.BallX, cfg.BallY, S, S);
                if (vs.Contains(saved)) p = new Point(cfg.BallX, cfg.BallY);
            }
            Location = p;
            SnapToCorner();

            menu.Items.Add("Configurações", null, delegate { OpenSettings(); });
            menu.Items.Add("Ditado por voz (liga/desliga)", null, delegate { ToggleDictation(); });
            menu.Items.Add("Gravar áudio sem parar (liga/desliga)", null, delegate { ToggleRecorder(); });
            menu.Items.Add("Abrir pasta das gravações", null, delegate
            {
                try { Directory.CreateDirectory(Dictation.RecDir); Process.Start("explorer.exe", "\"" + Dictation.RecDir + "\""); } catch { }
            });
            menu.Items.Add("Abrir pasta dos prints", null, delegate
            {
                try { Directory.CreateDirectory(cfg.Folder); Process.Start("explorer.exe", "\"" + cfg.Folder + "\""); } catch { }
            });
            menu.Items.Add("Abrir registro (log) para diagnóstico", null, delegate
            {
                try
                {
                    Directory.CreateDirectory(Config.Dir);
                    string lp = Path.Combine(Config.Dir, "log.txt");
                    if (!File.Exists(lp)) File.WriteAllText(lp, "(registro vazio)" + Environment.NewLine, Encoding.UTF8);
                    Process.Start("notepad.exe", "\"" + lp + "\"");
                }
                catch { }
            });
            menu.Items.Add("-");
            menu.Items.Add("Fechar o programa", null, delegate { Application.Exit(); });

            topTimer.Interval = 2000;
            topTimer.Tick += delegate
            {
                // Com a janela de configuracoes aberta NAO mexe na ordem das janelas
                // (isso fechava a lista de teclas assim que abria).
                if (settingsOpen || dragging) return;
                if (Visible && !busy)
                    Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                List<Form> tops = Wanted(); tops.Add(arrow); tops.Add(quit);
                foreach (Form f in tops)
                    if (f.Visible && !busy)
                        Native.SetWindowPos(f.Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            };
            topTimer.Start();
        }

        protected override int Dim { get { return S + 6; } }

        // ---- desenho ----
        protected override void DrawContent(Graphics g)
        {
            // Dois circulos apenas: o corpo translucido e o ponto central.
            RectangleF body = new RectangleF(0, 0, S, S);
            using (LinearGradientBrush br = new LinearGradientBrush(body, Color.FromArgb(112, 120, 131), Color.FromArgb(48, 54, 62), 60f))
                g.FillEllipse(br, body);
            using (SolidBrush dot = new SolidBrush(Color.FromArgb(220, 245, 245, 245)))
                g.FillEllipse(dot, 14f, 14f, 16f, 16f);
            if (hover) DrawGear(g);
        }

        // Engrenagem desenhada em vetor (nitida em qualquer tela), sobre um disco escuro com aro branco.
        void DrawGear(Graphics g)
        {
            float cx = gearRect.X + gearRect.Width / 2f, cy = gearRect.Y + gearRect.Height / 2f;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 20, 28, 40)))
                g.FillEllipse(b, gearRect.X, gearRect.Y, gearRect.Width, gearRect.Height);
            using (Pen ring = new Pen(Color.FromArgb(255, 255, 255, 255), 1.5f))
                g.DrawEllipse(ring, gearRect.X + 0.75f, gearRect.Y + 0.75f, gearRect.Width - 1.5f, gearRect.Height - 1.5f);
            using (Pen teeth = new Pen(Color.White, 2.5f))
            using (Pen rim = new Pen(Color.White, 2.0f))
            {
                teeth.StartCap = LineCap.Flat; teeth.EndCap = LineCap.Flat;
                for (int i = 0; i < 6; i++)
                {
                    double a = i * Math.PI / 3 + Math.PI / 6;
                    g.DrawLine(teeth, cx + (float)(Math.Cos(a) * 3.8), cy + (float)(Math.Sin(a) * 3.8),
                                      cx + (float)(Math.Cos(a) * 6.3), cy + (float)(Math.Sin(a) * 6.3));
                }
                g.DrawEllipse(rim, cx - 3.4f, cy - 3.4f, 6.8f, 6.8f);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; SetAlpha(HoverAlpha); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; SetAlpha(down ? HoverAlpha : IdleAlpha); base.OnMouseLeave(e); }

        // ---- arrastar as duas bolinhas juntas ----
        // Bolinhas que andam junto com a do print (do lado de dentro da tela), na ordem: microfone, webcam, video.
        List<Form> Wanted()
        {
            List<Form> l = new List<Form>();
            if (!expanded) return l;
            if (cfg.ShowMic && mic != null) l.Add(mic);
            if (cfg.ShowObs && camBall != null) { l.Add(camBall); l.Add(vidBall); }
            return l;
        }

        public void PairDown()
        {
            down = true; dragging = false;
            downScreen = Cursor.Position;
            ballStart = Location;
            List<Form> w = Wanted();
            for (int k = 0; k < w.Count && k < 3; k++) fStart[k] = w[k].Location;
            planVertical = cfg.Vertical;
        }

        public void PairMove()
        {
            if (!down) return;
            Point cur = Cursor.Position;
            int dx = cur.X - downScreen.X, dy = cur.Y - downScreen.Y;
            if (!dragging)
            {
                if (Math.Abs(dx) <= 4 && Math.Abs(dy) <= 4) return;
                dragging = true;
                arrow.Visible = false; quit.Visible = false;
            }
            Location = new Point(ballStart.X + dx, ballStart.Y + dy);
            List<Form> w = Wanted();
            for (int k = 0; k < w.Count && k < 3; k++)
                if (w[k].Visible) w[k].Location = new Point(fStart[k].X + dx, fStart[k].Y + dy);
            ComputePlan(cur);
            ghostA.Location = planBall;
            if (!ghostA.Visible) ghostA.Show();
            for (int k = 0; k < w.Count && k < 3; k++)
            {
                ghostsF[k].Location = planF[k];
                if (!ghostsF[k].Visible) ghostsF[k].Show();
            }
        }

        // Retorna true se foi um arrasto (e entao nao deve contar como clique).
        public bool PairUp()
        {
            if (!down) return false;
            down = false;
            bool was = dragging;
            dragging = false;
            ghostA.Hide();
            foreach (GhostForm g in ghostsF) g.Hide();
            if (was)
            {
                cfg.Vertical = planVertical;
                Location = planBall;
                PositionMic();
                ApplyVisibility();
                cfg.BallX = Left; cfg.BallY = Top; cfg.Save();
            }
            if (!hover) SetAlpha(IdleAlpha);
            return was;
        }

        // Pelo cursor: canto da tela mais proximo e, pela direcao do arrasto, o formato do conjunto.
        // Perto da lateral e "mais acima/abaixo" -> uma bolinha em cima da outra.
        // Perto do chao/teto e "mais para dentro" -> lado a lado.
        void ComputePlan(Point cur)
        {
            Rectangle wa = Screen.FromPoint(cur).WorkingArea;
            bool right = cur.X > wa.Left + wa.Width / 2;
            bool bottom = cur.Y > wa.Top + wa.Height / 2;
            int ax = right ? wa.Right - cur.X : cur.X - wa.Left;
            int ay = bottom ? wa.Bottom - cur.Y : cur.Y - wa.Top;
            if (ay - ax > S / 2) planVertical = true;
            else if (ax - ay > S / 2) planVertical = false;
            planBall = new Point(right ? wa.Right - S - CornerGap : wa.Left + CornerGap,
                                 bottom ? wa.Bottom - S - CornerGap : wa.Top + CornerGap);
            for (int k = 0; k < 3; k++)
            {
                int off = (S + PairGap) * (k + 1);
                if (planVertical) planF[k] = new Point(planBall.X, bottom ? planBall.Y - off : planBall.Y + off);
                else planF[k] = new Point(right ? planBall.X - off : planBall.X + off, planBall.Y);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) PairDown();
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            PairMove();
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right) { menu.Show(Cursor.Position); return; }
            if (e.Button != MouseButtons.Left) return;
            bool wasDown = down;
            bool dragged = PairUp();
            if (!wasDown || dragged) return;
            if (gearRect.Contains(e.Location)) OpenSettings();
            else DoCapture();
        }

        void OpenSettings()
        {
            toast.Hide();
            settingsOpen = true;
            try
            {
                using (SettingsForm f = new SettingsForm(cfg))
                {
                    f.ShowDialog();
                    if (f.QuitRequested) { Application.Exit(); return; }
                }
            }
            finally { settingsOpen = false; }
            ApplyHotkey(true);
            if (mic != null)
            {
                if (!cfg.ShowMic) StopDictation();
                PositionMic();
                ApplyVisibility();
            }
        }

        // A bolinha do microfone fica ao lado (ou embaixo/em cima) da bolinha do print, do lado de dentro da tela.
        void PositionMic()
        {
            if (mic == null || dragging) return;
            Rectangle wa = Screen.FromRectangle(Bounds).WorkingArea;
            bool right = (Left + S / 2) > (wa.Left + wa.Width / 2);
            bool bottom = (Top + S / 2) > (wa.Top + wa.Height / 2);
            List<Form> w = Wanted();
            for (int k = 0; k < w.Count; k++)
            {
                int off = (S + PairGap) * (k + 1);
                if (cfg.Vertical) w[k].Location = new Point(Left, bottom ? Top - off : Top + off);
                else w[k].Location = new Point(right ? Left - off : Left + off, Top);
            }
            if (arrow == null) return;
            int gx = cfg.Vertical ? 0 : (right ? -1 : 1), gy = cfg.Vertical ? (bottom ? -1 : 1) : 0;
            int n = w.Count;
            int edge = S / 2 + (S + PairGap) * n;
            int d1 = edge + 6 + 7, d2 = edge + 6 + 14 + 4 + 9;
            int cx0 = Left + S / 2, cy0 = Top + S / 2;
            arrow.Location = new Point(cx0 + gx * d1 - 12, cy0 + gy * d1 - 12);
            quit.Location = new Point(cx0 + gx * d2 - 10, cy0 + gy * d2 - 10);
            int dir = gy < 0 ? 0 : gy > 0 ? 1 : gx < 0 ? 2 : 3;
            if (expanded) dir = dir ^ 1;          // aberto: aponta de volta (recolher)
            arrow.SetDir(dir);
        }

        // Mostra/esconde as bolinhas conforme aberto/recolhido.
        void ApplyVisibility()
        {
            if (mic == null || arrow == null) return;
            mic.Visible = expanded && cfg.ShowMic;
            camBall.Visible = expanded && cfg.ShowObs;
            vidBall.Visible = expanded && cfg.ShowObs;
            arrow.Visible = (cfg.ShowMic || cfg.ShowObs) && !dragging;
            quit.Visible = expanded && cfg.ShowObs && !dragging;
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            PositionMic();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (mic != null)
            {
                PositionMic();
                ApplyVisibility();
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Dictation dd = dict;
            StopDictation();
            if (dd != null && dd.FileMode) dd.WaitStopped(2500);   // deixa terminar de gravar o arquivo
            if (camRec) { try { string pth; obs.StopRecord(out pth); } catch { } }
            base.OnFormClosed(e);
        }

        void PostToUi(MethodInvoker a) { try { BeginInvoke(a); } catch { } }

        void ToggleDictation()
        {
            try { ToggleDictationCore(); }
            catch (Exception ex)
            {
                Log.Write("ToggleDictation: " + ex);
                toast.ShowText("Erro no ditado: " + ex.Message, null, 15000);
            }
        }

        static string Fmt(double s)
        {
            int n = (int)s;
            return n >= 3600 ? string.Format("{0}:{1:00}:{2:00}", n / 3600, n / 60 % 60, n % 60) : string.Format("{0}:{1:00}", n / 60, n % 60);
        }

        // Gravador de verdade: grava direto num arquivo, sem parar, ate clicar de novo.
        void ToggleRecorder()
        {
            try
            {
                if (settingsOpen) return;
                if (dict != null && dict.Running) { StopDictation(); return; }
                Dictation d = new Dictation("", cfg.GroqModel, cfg.Language);
                d.FileMode = true;
                d.Error += delegate(string msg) { PostToUi(delegate { toast.ShowText("Gravação: " + msg, null, 20000); }); };
                d.Stopped += delegate { PostToUi(delegate { if (dict == d) StopDictation(); }); };
                d.Saved += delegate(string path, double secs)
                {
                    PostToUi(delegate { toast.ShowText("Gravação salva (" + Fmt(secs) + ")\n" + Path.GetFileName(path) + "\nClique aqui para abrir a pasta.", path, 10000); });
                };
                string err = d.Start();
                if (err != null) { toast.ShowText("Gravação: " + err, null, 15000); return; }
                dict = d;
                mic.Source = d;
                mic.FileMode = true;
                mic.SetRecording(true);
                toast.ShowText("Gravando áudio sem parar.\nClique no microfone (ou na bolinha vermelha) para encerrar.", null, 5000);
            }
            catch (Exception ex)
            {
                Log.Write("ToggleRecorder: " + ex);
                toast.ShowText("Erro na gravação: " + ex.Message, null, 15000);
            }
        }

        void ToggleDictationCore()
        {
            if (settingsOpen) return;
            if (dict != null && dict.Running) { StopDictation(); return; }
            string key = cfg.GetGroqKey();
            Log.Write("Ditado: clique no microfone; chave do Groq " + (key.Length == 0 ? "AUSENTE" : "presente"));
            if (key.Length == 0)
            {
                toast.ShowText("Falta a chave do Groq (grátis) para o ditado. Abra a engrenagem e cole a chave.", null, 8000);
                return;
            }
            Dictation d = new Dictation(key, cfg.GroqModel, cfg.Language);
            d.IdleStopSeconds = cfg.IdleStopSeconds;
            d.Error += delegate(string msg) { PostToUi(delegate { toast.ShowText("Ditado: " + msg, null, 20000); }); };
            d.Info += delegate(string msg) { PostToUi(delegate { if (dict == d) toast.ShowText(msg, null, 2500); }); };
            d.Stopped += delegate { PostToUi(delegate { if (dict == d) StopDictation(); }); };
            string err = d.Start();
            if (err != null) { toast.ShowText("Ditado: " + err, null, 20000); return; }
            dict = d;
            mic.Source = d;
            mic.SetRecording(true);
        }

        void StopDictation()
        {
            if (dict != null) dict.Stop();
            dict = null;
            if (mic != null) { mic.Source = null; mic.SetRecording(false); }
        }

        // Leva a bolinha para o canto mais proximo (da tela onde ela esta).
        void SnapToCorner()
        {
            Rectangle wa = Screen.FromRectangle(Bounds).WorkingArea;
            bool right = (Left + S / 2) > (wa.Left + wa.Width / 2);
            bool bottom = (Top + S / 2) > (wa.Top + wa.Height / 2);
            Location = new Point(right ? wa.Right - S - CornerGap : wa.Left + CornerGap,
                                 bottom ? wa.Bottom - S - CornerGap : wa.Top + CornerGap);
            PositionMic();
        }

        // Atalho global (F9 etc.): faz o mesmo que clicar na bolinha.
        void ApplyHotkey(bool warn)
        {
            if (!IsHandleCreated) return;
            Native.UnregisterHotKey(Handle, 1);
            Native.UnregisterHotKey(Handle, 2);
            string failed = null;
            uint vk = HotKeys.Vk(cfg.HotKey);
            if (vk != 0 && !Native.RegisterHotKey(Handle, 1, Native.MOD_NOREPEAT, vk)) failed = cfg.HotKey;
            uint vk2 = HotKeys.Vk(cfg.HotKey2);
            if (vk2 != 0 && (vk2 == vk || !Native.RegisterHotKey(Handle, 2, Native.MOD_NOREPEAT, vk2))) failed = cfg.HotKey2;
            if (failed != null && warn)
                toast.ShowText("Não consegui usar a tecla " + failed + " (outro programa já usa, ou é igual à outra). Escolha outra nas configurações.", null, 8000);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyHotkey(false);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            Native.UnregisterHotKey(Handle, 1);
            Native.UnregisterHotKey(Handle, 2);
            base.OnHandleDestroyed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == 1) { if (!settingsOpen) DoCapture(); return; }
                if (id == 2) { ToggleDictation(); return; }
            }
            base.WndProc(ref m);
        }

        static Bitmap Grab(Rectangle r)
        {
            Bitmap b = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                bool ok = false;
                try
                {
                    IntPtr dst = g.GetHdc();
                    try
                    {
                        IntPtr src = Native.GetDC(IntPtr.Zero);
                        try { ok = Native.BitBlt(dst, 0, 0, r.Width, r.Height, src, r.X, r.Y, Native.SRCCOPY | Native.CAPTUREBLT); }
                        finally { Native.ReleaseDC(IntPtr.Zero, src); }
                    }
                    finally { g.ReleaseHdc(dst); }
                }
                catch (Exception ex) { Log.Write("BitBlt: " + ex); }
                if (!ok) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
            }
            return b;
        }

        static Bitmap Crop(Bitmap src, Rectangle r)
        {
            Bitmap b = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(b))
                g.DrawImage(src, new Rectangle(0, 0, r.Width, r.Height), r, GraphicsUnit.Pixel);
            return b;
        }

        static Form MakeOwner()
        {
            Form o = new Form();
            o.FormBorderStyle = FormBorderStyle.None;
            o.ShowInTaskbar = false;
            o.TopMost = true;
            o.StartPosition = FormStartPosition.Manual;
            o.Location = new Point(-32000, -32000);
            o.Size = new Size(1, 1);
            o.Show();
            return o;
        }

        void HideFollowers()
        {
            hiddenForCapture.Clear();
            foreach (Form f in Wanted()) if (f.Visible) { hiddenForCapture.Add(f); f.Visible = false; }
            foreach (Form f in new Form[] { arrow, quit }) if (f != null && f.Visible) { hiddenForCapture.Add(f); f.Visible = false; }
        }
        void RestoreFollowers()
        {
            foreach (Form f in hiddenForCapture) f.Visible = true;
            hiddenForCapture.Clear();
        }

        // ---- camera virtual (OBS) ----
        void RunObs(string msg, Func<string> work, Action ok)
        {
            if (settingsOpen) return;
            if (msg != null) toast.ShowText(msg, null, 6000);
            obs.VideoFile = cfg.VideoFile ?? "";
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err;
                try { err = work(); } catch (Exception ex) { err = ex.Message; Log.Write("RunObs: " + ex); }
                PostToUi(delegate
                {
                    if (err != null) { toast.ShowText("Câmera virtual: " + err, null, 20000); return; }
                    toast.Hide();
                    if (ok != null) ok();
                });
            });
        }

        // Botao vermelho: desliga a camera virtual e fecha o OBS Studio que ficou escondido.
        void QuitObs()
        {
            if (settingsOpen) return;
            if (camRec) { toast.ShowText("Pare a gravação da webcam antes de fechar o OBS.", null, 4000); return; }
            RunObs("Fechando o OBS...", delegate { return obs.Quit(); },
                delegate { camBall.SetActive(false); vidBall.SetActive(false); toast.ShowText("OBS fechado. A câmera virtual está desligada.", null, 3000); });
        }

        void CamClick()
        {
            if (camBall.IsActive)       // ja esta no ar: clicar de novo desliga a camera virtual
            {
                RunObs(null, delegate { return obs.StopCam(); },
                    delegate { camBall.SetActive(false); vidBall.SetActive(false); toast.ShowText("Câmera virtual desligada.", null, 2500); });
                return;
            }
            RunObs("Ligando a webcam (na primeira vez o OBS abre escondido, pode levar uns segundos)...",
                delegate { return obs.ShowScene(ObsController.SceneCam); },
                delegate { camBall.SetActive(true); vidBall.SetActive(false); toast.ShowText("Webcam ao vivo na câmera virtual.", null, 2500); });
        }

        void VidClick()
        {
            if (vidBall.IsActive)       // ja esta no ar: clicar de novo desliga a camera virtual
            {
                RunObs(null, delegate { return obs.StopCam(); },
                    delegate { camBall.SetActive(false); vidBall.SetActive(false); toast.ShowText("Câmera virtual desligada.", null, 2500); });
                return;
            }
            if (string.IsNullOrEmpty(cfg.VideoFile) || !File.Exists(cfg.VideoFile)) { VidPick(true); return; }
            RunObs("Trocando para o vídeo gravado...",
                delegate { return obs.ShowScene(ObsController.SceneVid); },
                delegate { camBall.SetActive(false); vidBall.SetActive(true); toast.ShowText("Vídeo gravado na câmera virtual.", null, 2500); });
        }

        void VidPick(bool thenShow)
        {
            string path = null;
            Form owner = MakeOwner();
            try
            {
                using (OpenFileDialog d = new OpenFileDialog())
                {
                    d.Title = "Escolha o vídeo da webcam";
                    d.Filter = "Vídeos|*.mkv;*.mp4;*.mov;*.flv;*.avi;*.webm|Todos os arquivos|*.*";
                    try { Directory.CreateDirectory(ObsController.VideosDir); d.InitialDirectory = ObsController.VideosDir; } catch { }
                    if (d.ShowDialog(owner) == DialogResult.OK) path = d.FileName;
                }
            }
            finally { owner.Close(); owner.Dispose(); }
            if (path == null) return;
            cfg.VideoFile = path; cfg.Save();
            RunObs("Carregando o vídeo...",
                delegate
                {
                    string err = obs.SetVideo(path);
                    if (err == null && thenShow) err = obs.ShowScene(ObsController.SceneVid);
                    return err;
                },
                delegate
                {
                    if (thenShow) { camBall.SetActive(false); vidBall.SetActive(true); }
                    toast.ShowText("Vídeo escolhido: " + Path.GetFileName(path) + (thenShow ? "\nNo ar na câmera virtual." : "\nClique na bolinha roxa para colocá-lo no ar."), null, 5000);
                });
        }

        void CamRecToggle()
        {
            if (camRec) { StopCamRec(); return; }
            RunObs("Preparando a gravação da webcam...",
                delegate { return obs.StartRecord(); },
                delegate
                {
                    camRec = true;
                    camBall.SetRecording(true); camBall.SetActive(true); vidBall.SetActive(false);
                    recTimer.Interval = cfg.CamRecSeconds * 1000;
                    recTimer.Start();
                    toast.ShowText("Gravando a webcam por " + Fmt(cfg.CamRecSeconds) + ". Fique natural.\nClique na bolinha vermelha para parar antes.", null, 6000);
                });
        }

        void StopCamRec()
        {
            if (!camRec) return;
            camRec = false;
            recTimer.Stop();
            camBall.SetRecording(false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string path = null;
                string err = obs.StopRecord(out path);
                if (err == null && path != null)
                {
                    Thread.Sleep(1200);                      // o OBS termina de fechar o arquivo
                    string e2 = obs.SetVideo(path);          // ja deixa este como o video gravado atual
                    PostToUi(delegate
                    {
                        cfg.VideoFile = path; cfg.Save();
                        toast.ShowText("Vídeo da webcam salvo e escolhido\n" + Path.GetFileName(path) + (e2 != null ? "\n(" + e2 + ")" : "\nClique na bolinha roxa para colocá-lo no ar."), path, 10000);
                    });
                }
                else PostToUi(delegate { toast.ShowText("Câmera virtual: " + (err ?? "o OBS não informou o arquivo"), null, 15000); });
            });
        }

        void DoCapture()
        {
            if (busy) return;
            busy = true;
            Bitmap bmp = null;
            DateTime when = DateTime.Now;
            try
            {
                Rectangle scr = Screen.FromControl(this).Bounds;
                toast.Hide();
                Visible = false;
                HideFollowers();
                Application.DoEvents();
                Thread.Sleep(170);
                if (cfg.CropMode)
                {
                    Rectangle vs = SystemInformation.VirtualScreen;
                    using (Bitmap full = Grab(vs))
                    {
                        Rectangle sel = SelectionForm.Pick(full, vs);
                        if (!sel.IsEmpty) bmp = Crop(full, sel);
                    }
                }
                else bmp = Grab(scr);
            }
            catch (Exception ex)
            {
                Log.Write("DoCapture: " + ex);
                bmp = null;
                busy = false;
                Visible = true;
                RestoreFollowers();
                toast.ShowText("Erro ao capturar: " + ex.Message, null, 7000);
                return;
            }
            Visible = true;
            RestoreFollowers();
            SetAlpha(HoverAlpha);

            if (bmp == null) { busy = false; return; } // recorte cancelado

            bool ai = cfg.UseAI;
            string key = cfg.GetKey();
            string warn = null;
            if (ai && key.Length == 0) { ai = false; warn = "Descrição automática ligada, mas falta a chave (abra a engrenagem)."; }
            if (!ai) { Finish(bmp, when, "", warn); return; }

            toast.ShowText("Gerando descrição...", null, 0);
            string model = cfg.Model;
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                string err;
                string desc = Ai.Describe(bmp, key, model, out err);
                try
                {
                    BeginInvoke(new MethodInvoker(delegate
                    {
                        Finish(bmp, when, desc, err == null ? null : "Sem descrição (" + err + ")");
                    }));
                }
                catch (Exception ex) { Log.Write("BeginInvoke: " + ex); }
            });
        }

        // Copia o print para a area de transferencia (Ctrl+V cola em qualquer programa).
        static bool CopyToClipboard(Bitmap bmp)
        {
            for (int i = 0; i < 6; i++)
            {
                try
                {
                    using (Bitmap copy = new Bitmap(bmp))
                        Clipboard.SetDataObject(copy, true, 5, 100);   // true = continua disponivel mesmo se o programa fechar
                    return true;
                }
                catch (Exception ex)
                {
                    Log.Write("Clipboard (tentativa " + (i + 1) + "): " + ex.Message);
                    Thread.Sleep(120);
                }
            }
            return false;
        }

        void Finish(Bitmap bmp, DateTime when, string desc, string warn)
        {
            bool copied = CopyToClipboard(bmp);
            try
            {
                string name = Naming.Build(cfg.NextNumber, when, desc);
                string path = null;
                if (cfg.AskBeforeSave)
                {
                    Form owner = MakeOwner();
                    try
                    {
                        using (SaveFileDialog d = new SaveFileDialog())
                        {
                            d.Filter = "Imagem PNG|*.png";
                            d.FileName = name;
                            try { Directory.CreateDirectory(cfg.Folder); d.InitialDirectory = cfg.Folder; } catch { }
                            if (d.ShowDialog(owner) == DialogResult.OK) path = d.FileName;
                        }
                    }
                    finally { owner.Close(); owner.Dispose(); }
                    if (path == null) { toast.Hide(); return; }
                }
                else
                {
                    Directory.CreateDirectory(cfg.Folder);
                    path = Path.Combine(cfg.Folder, name);
                }
                bmp.Save(path, ImageFormat.Png);
                cfg.NextNumber++;
                cfg.Save();
                toast.ShowText((copied ? "Print salvo e copiado (Ctrl+V cola)\n" : "Print salvo (não consegui copiar para a área de transferência)\n") + Path.GetFileName(path) + (warn != null ? "\n" + warn : ""), path, warn != null ? 9000 : 5000);
            }
            catch (Exception ex)
            {
                Log.Write("Finish: " + ex);
                toast.ShowText("Erro ao salvar: " + ex.Message, null, 8000);
            }
            finally
            {
                bmp.Dispose();
                busy = false;
            }
        }
    }

    static class Program
    {
        public static Action<string> ErrorHook;
        [STAThread]
        static void Main()
        {
            bool created;
            using (Mutex m = new Mutex(true, "PrintVoz_InstanciaUnica", out created))
            {
                if (!created) return;
                Native.SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
                {
                    Log.Write("ThreadException: " + e.Exception);
                    try { Action<string> h = ErrorHook; if (h != null) h(e.Exception.Message); } catch { }
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Log.Write("UnhandledException: " + e.ExceptionObject); };
                Config cfg = Config.Load();
                Startup.EnsureDefault(cfg);
                Application.Run(new BallForm(cfg));
            }
        }
    }
}
