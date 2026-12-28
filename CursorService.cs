using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace CursorRotatorWin
{
    public static class RegistryUtil
    {
        public const string CursorsKey = @"Control Panel\Cursors";
        public const string SchemesKey = @"Control Panel\Cursors\Schemes";
        public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static Dictionary<string, string> ReadCurrent()
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(CursorsKey, false))
                {
                    for (int i = 0; i < Roles.All.Length; i++)
                    {
                        string rn = Roles.All[i].Name;
                        object v = k == null ? null : k.GetValue(rn);
                        d[rn] = v == null ? "" : Convert.ToString(v).Trim();
                    }
                }
            }
            catch
            {
                for (int i = 0; i < Roles.All.Length; i++) d[Roles.All[i].Name] = "";
            }
            return d;
        }

        public static void WriteCursors(Dictionary<string, string> cursors)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(CursorsKey, true))
            {
                if (k != null)
                {
                    for (int i = 0; i < Roles.All.Length; i++)
                    {
                        string rn = Roles.All[i].Name;
                        string val = "";
                        if (cursors != null && cursors.ContainsKey(rn)) val = (cursors[rn] ?? "").Trim();
                        k.SetValue(rn, val, RegistryValueKind.ExpandString);
                    }
                }
            }
            Native.SystemParametersInfo(Native.SPI_SETCURSORS, 0, IntPtr.Zero,
                Native.SPIF_UPDATEINIFILE | Native.SPIF_SENDCHANGE);
        }

        public static Dictionary<string, string> ListSystemSchemes()
        {
            Dictionary<string, string> result = new Dictionary<string, string>();
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(SchemesKey, false))
                {
                    if (k == null) return result;
                    string[] names = k.GetValueNames();
                    for (int i = 0; i < names.Length; i++)
                    {
                        string name = names[i];
                        if (string.IsNullOrEmpty(name)) continue;
                        object v = k.GetValue(name);
                        if (v != null) result[name] = Convert.ToString(v);
                    }
                }
            }
            catch { }
            return result;
        }

        public static bool IsAutostartEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    return k != null && k.GetValue(AppPaths.RunValueName) != null;
                }
            }
            catch { return false; }
        }

        public static void SetAutostart(bool enable)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k == null) return;
                if (enable)
                {
                    string cmd = "\"" + AppPaths.ExePath + "\" --autostart";
                    k.SetValue(AppPaths.RunValueName, cmd, RegistryValueKind.String);
                }
                else
                {
                    if (k.GetValue(AppPaths.RunValueName) != null) k.DeleteValue(AppPaths.RunValueName, false);
                }
            }
        }
    }

    public static class CursorImages
    {
        private static readonly Dictionary<string, Bitmap> Cache = new Dictionary<string, Bitmap>();

        public static Bitmap Get(string path, int size)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string expanded = "";
            try { expanded = Environment.ExpandEnvironmentVariables(path); } catch { return null; }
            if (!File.Exists(expanded)) return null;
            string key = expanded.ToLowerInvariant() + "|" + size;
            Bitmap cached;
            if (Cache.TryGetValue(key, out cached)) return cached;
            Bitmap bmp = Render(expanded, size);
            if (bmp != null) Cache[key] = bmp;
            return bmp;
        }

        private static Bitmap Render(string path, int size)
        {
            IntPtr h = IntPtr.Zero;
            try
            {
                h = Native.LoadImage(IntPtr.Zero, path, Native.IMAGE_CURSOR, 0, 0, Native.LR_LOADFROMFILE);
                if (h == IntPtr.Zero) return null;
                Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    IntPtr hdc = g.GetHdc();
                    Native.DrawIconEx(hdc, 0, 0, h, size, size, 0, IntPtr.Zero, Native.DI_NORMAL);
                    g.ReleaseHdc(hdc);
                }
                return bmp;
            }
            catch { return null; }
            finally
            {
                if (h != IntPtr.Zero) Native.DestroyCursor(h);
            }
        }
    }

    public class ThumbEntry
    {
        public Bitmap Static;
        public List<Bitmap> Frames;
        public List<int> Durations;
        public int TotalMs;
        public bool IsAnimated { get { return Frames != null && Frames.Count > 1; } }

        public Bitmap FrameAt(long elapsedMs)
        {
            if (!IsAnimated) return Static;
            if (TotalMs <= 0) return Frames[0];
            long t = elapsedMs % TotalMs;
            for (int i = 0; i < Frames.Count; i++)
            {
                int d = i < Durations.Count ? Durations[i] : 60;
                if (t < d) return Frames[i];
                t -= d;
            }
            return Frames[0];
        }
    }

    public static class CursorThumbs
    {
        private static readonly Dictionary<string, ThumbEntry> Cache = new Dictionary<string, ThumbEntry>();

        public static ThumbEntry Get(string path, int size)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string expanded;
            try { expanded = Environment.ExpandEnvironmentVariables(path); } catch { return null; }
            if (!File.Exists(expanded)) return null;
            string key = expanded.ToLowerInvariant() + "|" + size;
            ThumbEntry ent;
            if (Cache.TryGetValue(key, out ent)) return ent;
            ent = Build(expanded, size);
            Cache[key] = ent;
            return ent;
        }

        private static byte[] ConvertCurToIco(byte[] data)
        {
            if (data == null || data.Length < 6) return null;
            ushort type = BitConverter.ToUInt16(data, 2);
            if (type == 1) return data;
            if (type != 2) return null;
            byte[] b = new byte[data.Length];
            Array.Copy(data, b, data.Length);
            b[2] = 1; b[3] = 0;
            int count = BitConverter.ToUInt16(b, 4);
            for (int i = 0; i < count; i++)
            {
                int off = 6 + i * 16;
                if (off + 16 > b.Length) break;
                int imgOff = BitConverter.ToInt32(b, off + 12);
                int planes = 1, bits = 32;
                if (imgOff + 16 <= b.Length)
                {
                    bool png = b[imgOff] == 0x89 && b[imgOff + 1] == 0x50 && b[imgOff + 2] == 0x4E && b[imgOff + 3] == 0x47;
                    if (!png)
                    {
                        int p = BitConverter.ToUInt16(b, imgOff + 12);
                        int bc = BitConverter.ToUInt16(b, imgOff + 14);
                        if (p > 0) planes = p;
                        if (bc > 0) bits = bc;
                    }
                }
                b[off + 4] = (byte)(planes & 0xFF);
                b[off + 5] = (byte)((planes >> 8) & 0xFF);
                b[off + 6] = (byte)(bits & 0xFF);
                b[off + 7] = (byte)((bits >> 8) & 0xFF);
            }
            return b;
        }

        private static Bitmap LoadCursorBitmap(byte[] curBytes)
        {
            try
            {
                byte[] ico = ConvertCurToIco(curBytes);
                if (ico == null) return null;
                using (MemoryStream ms = new MemoryStream(ico))
                using (Icon ic = new Icon(ms))
                {
                    Bitmap bmp = ic.ToBitmap();
                    return bmp;
                }
            }
            catch { return null; }
        }

        private static double Lanczos3(double x)
        {
            x = Math.Abs(x);
            if (x < 1e-6) return 1.0;
            if (x >= 3.0) return 0.0;
            double px = Math.PI * x;
            return (Math.Sin(px) / px) * (Math.Sin(px / 3.0) / (px / 3.0));
        }

        private static Bitmap ResizeBitmap(Bitmap src, int size)
        {
            if (src == null) return null;
            int sw = src.Width, sh = src.Height;
            if (sw <= 0 || sh <= 0) return null;
            Bitmap work = src;
            bool own = false;
            if (src.PixelFormat != PixelFormat.Format32bppArgb)
            {
                work = new Bitmap(sw, sh, PixelFormat.Format32bppArgb);
                using (Graphics gg = Graphics.FromImage(work))
                {
                    gg.Clear(Color.Transparent);
                    gg.DrawImage(src, new Rectangle(0, 0, sw, sh));
                }
                own = true;
            }
            byte[] spx = new byte[sw * sh * 4];
            BitmapData sbd = work.LockBits(new Rectangle(0, 0, sw, sh), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (int y = 0; y < sh; y++)
                    Marshal.Copy(IntPtr.Add(sbd.Scan0, y * sbd.Stride), spx, y * sw * 4, sw * 4);
            }
            finally { work.UnlockBits(sbd); }
            if (own) work.Dispose();

            double[] hbuf = new double[size * sh * 4];
            double scaleX = (double)sw / size;
            double supportX = 3.0 * Math.Max(1.0, scaleX);
            for (int dx = 0; dx < size; dx++)
            {
                double center = (dx + 0.5) * scaleX - 0.5;
                int left = (int)Math.Ceiling(center - supportX);
                int right = (int)Math.Floor(center + supportX);
                int n = right - left + 1;
                double[] wts = new double[n];
                double wsum = 0.0;
                for (int i = 0; i < n; i++)
                {
                    double w = Lanczos3((left + i - center) / Math.Max(1.0, scaleX));
                    wts[i] = w; wsum += w;
                }
                if (Math.Abs(wsum) < 1e-12) wsum = 1.0;
                for (int sy = 0; sy < sh; sy++)
                {
                    double b = 0, g = 0, r = 0, a = 0;
                    for (int i = 0; i < n; i++)
                    {
                        int sx = left + i;
                        if (sx < 0) sx = 0; else if (sx >= sw) sx = sw - 1;
                        double w = wts[i];
                        int o = (sy * sw + sx) * 4;
                        b += spx[o] * w; g += spx[o + 1] * w; r += spx[o + 2] * w; a += spx[o + 3] * w;
                    }
                    int ho = ((sy * size + dx) * 4);
                    hbuf[ho] = b / wsum; hbuf[ho + 1] = g / wsum; hbuf[ho + 2] = r / wsum; hbuf[ho + 3] = a / wsum;
                }
            }

            byte[] dpx = new byte[size * size * 4];
            double scaleY = (double)sh / size;
            double supportY = 3.0 * Math.Max(1.0, scaleY);
            for (int dy = 0; dy < size; dy++)
            {
                double center = (dy + 0.5) * scaleY - 0.5;
                int top = (int)Math.Ceiling(center - supportY);
                int bottom = (int)Math.Floor(center + supportY);
                int n = bottom - top + 1;
                double[] wts = new double[n];
                double wsum = 0.0;
                for (int i = 0; i < n; i++)
                {
                    double w = Lanczos3((top + i - center) / Math.Max(1.0, scaleY));
                    wts[i] = w; wsum += w;
                }
                if (Math.Abs(wsum) < 1e-12) wsum = 1.0;
                for (int dx = 0; dx < size; dx++)
                {
                    double b = 0, g = 0, r = 0, a = 0;
                    for (int i = 0; i < n; i++)
                    {
                        int sy = top + i;
                        if (sy < 0) sy = 0; else if (sy >= sh) sy = sh - 1;
                        double w = wts[i];
                        int ho = ((sy * size + dx) * 4);
                        b += hbuf[ho] * w; g += hbuf[ho + 1] * w; r += hbuf[ho + 2] * w; a += hbuf[ho + 3] * w;
                    }
                    int o = (dy * size + dx) * 4;
                    dpx[o] = (byte)Math.Max(0, Math.Min(255, Math.Round(b / wsum)));
                    dpx[o + 1] = (byte)Math.Max(0, Math.Min(255, Math.Round(g / wsum)));
                    dpx[o + 2] = (byte)Math.Max(0, Math.Min(255, Math.Round(r / wsum)));
                    dpx[o + 3] = (byte)Math.Max(0, Math.Min(255, Math.Round(a / wsum)));
                }
            }
            Bitmap dst = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            BitmapData dbd = dst.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (int y = 0; y < size; y++)
                    Marshal.Copy(dpx, y * size * 4, IntPtr.Add(dbd.Scan0, y * dbd.Stride), size * 4);
            }
            finally { dst.UnlockBits(dbd); }
            return dst;
        }

        private static void ParseAniChunks(byte[] d, int start, int end, List<byte[]> icons,
            ref uint[] rates, ref uint[] seq, ref uint[] anih)
        {
            int p = start;
            while (p + 8 <= end)
            {
                string cid = Encoding.ASCII.GetString(d, p, 4);
                long csizeL = BitConverter.ToUInt32(d, p + 4);
                int csize = csizeL > int.MaxValue ? int.MaxValue : (int)csizeL;
                int ds = p + 8;
                int de = Math.Min(end, ds + csize);
                if (cid == "LIST")
                {
                    if (ds + 4 <= end) ParseAniChunks(d, ds + 4, de, icons, ref rates, ref seq, ref anih);
                }
                else if (cid == "anih")
                {
                    if (csize >= 36)
                    {
                        anih = new uint[9];
                        for (int i = 0; i < 9; i++) anih[i] = BitConverter.ToUInt32(d, ds + i * 4);
                    }
                }
                else if (cid == "rate" || cid == "RATE")
                {
                    int cnt = csize / 4;
                    uint[] arr = new uint[cnt];
                    for (int i = 0; i < cnt; i++) arr[i] = BitConverter.ToUInt32(d, ds + i * 4);
                    rates = arr;
                }
                else if (cid == "seq " || cid == "SEQ ")
                {
                    int cnt = csize / 4;
                    uint[] arr = new uint[cnt];
                    for (int i = 0; i < cnt; i++) arr[i] = BitConverter.ToUInt32(d, ds + i * 4);
                    seq = arr;
                }
                else if (cid == "icon")
                {
                    int len = de - ds;
                    if (len > 6)
                    {
                        byte[] sub = new byte[len];
                        Array.Copy(d, ds, sub, 0, len);
                        icons.Add(sub);
                    }
                }
                long next = (long)ds + csize + (csize % 2);
                if (next <= p) break;
                p = (int)Math.Min((long)int.MaxValue, next);
            }
        }

        private static Bitmap DecodeCurToBitmap(byte[] data)
        {
            try
            {
                if (data == null || data.Length < 6) return null;
                ushort type = BitConverter.ToUInt16(data, 2);
                if (type != 2 && type != 1) return null;
                int count = BitConverter.ToUInt16(data, 4);
                if (count <= 0) return null;
                int bestOff = -1, bestSize = 0;
                int bestArea = -1;
                for (int i = 0; i < count; i++)
                {
                    int off = 6 + i * 16;
                    if (off + 16 > data.Length) break;
                    int w = data[off] == 0 ? 256 : data[off];
                    int h = data[off + 1] == 0 ? 256 : data[off + 1];
                    int sz = BitConverter.ToInt32(data, off + 8);
                    int imgOff = BitConverter.ToInt32(data, off + 12);
                    if (sz <= 0 || imgOff <= 0 || imgOff >= data.Length || imgOff + sz > data.Length) continue;
                    int area = w * h;
                    if (area > bestArea) { bestArea = area; bestOff = imgOff; bestSize = sz; }
                }
                if (bestOff < 0) return null;
                byte[] sub = new byte[bestSize];
                Array.Copy(data, bestOff, sub, 0, bestSize);
                if (sub.Length >= 8 && sub[0] == 0x89 && sub[1] == 0x50 && sub[2] == 0x4E && sub[3] == 0x47)
                {
                    using (MemoryStream ms = new MemoryStream(sub))
                    using (Bitmap tmp = new Bitmap(ms))
                    {
                        return new Bitmap(tmp);
                    }
                }
                if (sub.Length < 40) return null;
                int biSize = BitConverter.ToInt32(sub, 0);
                int biW = BitConverter.ToInt32(sub, 4);
                int biH = BitConverter.ToInt32(sub, 8);
                int bpp = BitConverter.ToUInt16(sub, 14);
                int comp = BitConverter.ToInt32(sub, 16);
                if (biSize < 40 || biW <= 0 || biH == 0 || comp != 0) return null;
                int w2 = biW;
                int h2 = Math.Abs(biH) / 2;
                if (h2 <= 0 || (bpp != 32 && bpp != 24)) return null;
                int stride = ((w2 * bpp + 31) / 32) * 4;
                int maskStride = ((w2 + 31) / 32) * 4;
                int pixOff = biSize;
                int pixSize = stride * h2;
                int maskOff = pixOff + pixSize;
                if (pixOff + pixSize > sub.Length) return null;
                bool topDown = biH < 0;
                bool anyAlpha = false;
                if (bpp == 32)
                {
                    for (int y = 0; y < h2 && !anyAlpha; y++)
                    {
                        int sr = pixOff + y * stride;
                        for (int x = 0; x < w2; x++)
                        {
                            if (sub[sr + x * 4 + 3] != 0) { anyAlpha = true; break; }
                        }
                    }
                }
                bool hasMask = maskOff + maskStride * h2 <= sub.Length;
                byte[] px = new byte[w2 * h2 * 4];
                for (int y = 0; y < h2; y++)
                {
                    int sy = topDown ? y : (h2 - 1 - y);
                    int sr = pixOff + sy * stride;
                    int mr = maskOff + sy * maskStride;
                    for (int x = 0; x < w2; x++)
                    {
                        int o = (y * w2 + x) * 4;
                        byte B, G, R, A;
                        if (bpp == 32)
                        {
                            B = sub[sr + x * 4]; G = sub[sr + x * 4 + 1]; R = sub[sr + x * 4 + 2]; A = sub[sr + x * 4 + 3];
                        }
                        else
                        {
                            B = sub[sr + x * 3]; G = sub[sr + x * 3 + 1]; R = sub[sr + x * 3 + 2]; A = 255;
                        }
                        if (!anyAlpha)
                        {
                            if (hasMask)
                            {
                                int bit = (sub[mr + (x >> 3)] >> (7 - (x & 7))) & 1;
                                A = (byte)(bit != 0 ? 0 : 255);
                            }
                            else A = 255;
                        }
                        px[o] = B; px[o + 1] = G; px[o + 2] = R; px[o + 3] = A;
                    }
                }
                Bitmap bmp = new Bitmap(w2, h2, PixelFormat.Format32bppArgb);
                BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w2, h2), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try
                {
                    for (int y = 0; y < h2; y++)
                        Marshal.Copy(px, y * w2 * 4, IntPtr.Add(bd.Scan0, y * bd.Stride), w2 * 4);
                }
                finally { bmp.UnlockBits(bd); }
                return bmp;
            }
            catch { return null; }
        }

private static Bitmap RenderCurBytes(byte[] curData, int size)
        {
            IntPtr h = IntPtr.Zero;
            Bitmap hi = null;
            try
            {
                if (curData == null || curData.Length < 6) return null;
                string dir = Path.Combine(Path.GetTempPath(), "CursorRotatorThumbs");
                Directory.CreateDirectory(dir);
                string hash;
                using (System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create())
                {
                    hash = BitConverter.ToString(md5.ComputeHash(curData)).Replace("-", "");
                }
                string tp = Path.Combine(dir, hash + ".cur");
                if (!File.Exists(tp)) File.WriteAllBytes(tp, curData);
                h = Native.LoadImage(IntPtr.Zero, tp, Native.IMAGE_CURSOR, 0, 0, Native.LR_LOADFROMFILE);
                if (h == IntPtr.Zero) return null;
                // 先画到 8 倍超采样透明画布，再高质量缩到 26px，避免直接 DrawIconEx 到小尺寸发糊
                int ss = Math.Max(64, size * 8);
                hi = new Bitmap(ss, ss, PixelFormat.Format32bppArgb);
                using (Graphics gh = Graphics.FromImage(hi))
                {
                    gh.Clear(Color.Transparent);
                    gh.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    gh.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    gh.CompositingQuality = CompositingQuality.HighQuality;
                    IntPtr hdc = gh.GetHdc();
                    Native.DrawIconEx(hdc, 0, 0, h, ss, ss, 0, IntPtr.Zero, Native.DI_NORMAL);
                    gh.ReleaseHdc(hdc);
                }
                Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.CompositingMode = CompositingMode.SourceOver;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    using (ImageAttributes ia = new ImageAttributes())
                    {
                        ia.SetWrapMode(WrapMode.TileFlipXY);
                        g.DrawImage(hi, new Rectangle(0, 0, size, size), 0, 0, hi.Width, hi.Height, GraphicsUnit.Pixel, ia);
                    }
                }
                return bmp;
            }
            catch { return null; }
            finally
            {
                if (hi != null) { try { hi.Dispose(); } catch { } }
                if (h != IntPtr.Zero) Native.DestroyCursor(h);
            }
        }

        private static ThumbEntry Build(string path, int size)
        {
            try
            {
                byte[] data = File.ReadAllBytes(path);
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".ani" && data.Length >= 12 &&
                    Encoding.ASCII.GetString(data, 0, 4) == "RIFF" &&
                    Encoding.ASCII.GetString(data, 8, 4) == "ACON")
                {
                    List<byte[]> icons = new List<byte[]>();
                    uint[] rates = null, seq = null, anih = null;
                    ParseAniChunks(data, 12, data.Length, icons, ref rates, ref seq, ref anih);
                    if (icons.Count > 0)
                    {
                        int nframes = icons.Count;
                        int jifRate = (anih != null && anih.Length > 7 && anih[7] > 0) ? (int)anih[7] : 6;
                        int nsteps = (anih != null && anih.Length > 2 && anih[2] > 0) ? (int)anih[2] : nframes;
                        List<int> seqIdx = new List<int>();
                        if (seq != null && seq.Length > 0)
                        {
                            for (int i = 0; i < seq.Length; i++) seqIdx.Add((int)(seq[i] % (uint)nframes));
                        }
                        else
                        {
                            for (int i = 0; i < Math.Max(1, nsteps); i++) seqIdx.Add(i % nframes);
                        }
                        if (seqIdx.Count > 16) seqIdx.RemoveRange(16, seqIdx.Count - 16);
                        Dictionary<int, Bitmap> frameMap = new Dictionary<int, Bitmap>();
                        List<Bitmap> frames = new List<Bitmap>();
                        List<int> durs = new List<int>();
                        for (int step = 0; step < seqIdx.Count; step++)
                        {
                            int fi = seqIdx[step];
                            Bitmap rb;
                            if (!frameMap.TryGetValue(fi, out rb))
                            {
                                Bitmap raw = DecodeCurToBitmap(icons[fi]);
                                if (raw != null) { rb = ResizeBitmap(raw, size); raw.Dispose(); }
                                else rb = RenderCurBytes(icons[fi], size);
                                frameMap[fi] = rb;
                            }
                            if (rb == null) continue;
                            int r = (rates != null && step < rates.Length && rates[step] > 0) ? (int)rates[step] : jifRate;
                            if (r < 1) r = 1;
                            if (r > 30) r = 30;
                            int dur = Math.Max(40, (int)Math.Round(1000.0 / r));
                            frames.Add(rb);
                            durs.Add(dur);
                        }
                        if (frames.Count > 0)
                        {
                            ThumbEntry ent = new ThumbEntry();
                            ent.Static = frames[0];
                            ent.Frames = frames;
                            ent.Durations = durs;
                            int total = 0;
                            for (int i = 0; i < durs.Count; i++) total += durs[i];
                            ent.TotalMs = total;
                            if (!ent.IsAnimated) { ent.Frames = null; ent.Durations = null; }
                            return ent;
                        }
                    }
                }
                Bitmap cur = DecodeCurToBitmap(data);
                if (cur != null) { Bitmap rs = ResizeBitmap(cur, size); cur.Dispose(); cur = rs; }
                else cur = RenderCurBytes(data, size);
                if (cur == null) cur = CursorImages.Get(path, size);
                if (cur == null) return null;
                ThumbEntry te = new ThumbEntry();
                te.Static = cur;
                return te;
            }
            catch { return null; }
        }
    }

    public static class CursorService
    {
        public static readonly string[] DefaultAeroFiles = new string[]
        {
            "aero_arrow.cur", "aero_helpsel.cur", "aero_working.ani", "aero_busy.ani",
            "aero_cross.cur", "aero_text.cur", "aero_pen.cur", "aero_unavail.cur",
            "aero_ns.cur", "aero_ew.cur", "aero_nwse.cur", "aero_nesw.cur",
            "aero_move.cur", "aero_up.cur", "aero_link.cur", "aero_pin.cur", "aero_person.cur"
        };

        public static Dictionary<string, string> MakeDefaultCursors()
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            string cdir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Cursors");
            for (int i = 0; i < Roles.All.Length; i++)
            {
                string fn = DefaultAeroFiles[i];
                string full = Path.Combine(cdir, fn);
                d[Roles.All[i].Name] = File.Exists(full) ? Path.Combine("%SystemRoot%", "Cursors", fn) : "";
            }
            return d;
        }

        public static string NormalizePathForCompare(string p)
        {
            if (string.IsNullOrEmpty(p)) return "";
            string exp = p;
            try { exp = Path.GetFullPath(Environment.ExpandEnvironmentVariables(p.Trim().Trim('"'))); } catch { }
            return exp.Replace('/', '\\').TrimEnd('\\').ToLowerInvariant();
        }

        public static string ResolveRaw(string raw, string type, string packFolder)
        {
            string r = (raw ?? "").Trim().Trim('"');
            if (r.Length == 0) return "";
            string norm = r.Replace('/', '\\');
            if (norm.IndexOf('%') >= 0)
            {
                string exp = Environment.ExpandEnvironmentVariables(norm);
                if (File.Exists(exp)) return exp;
                // 兼容系统指针路径缺失时按文件名在 Cursors 目录查找
                string fn = Path.GetFileName(exp);
                string alt = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Cursors", fn);
                if (File.Exists(alt)) return alt;
                return exp;
            }
            if (Path.IsPathRooted(norm)) return norm;
            if (type == "import" && !string.IsNullOrEmpty(packFolder))
            {
                if (norm.Contains("..")) return "";
                string baseDir = Path.Combine(AppPaths.DataDir, "imported_packs", packFolder);
                return Path.GetFullPath(Path.Combine(baseDir, norm));
            }
            if (type == "local")
            {
                return Path.GetFullPath(Path.Combine(AppPaths.DataDir, norm));
            }
            return norm;
        }

        public static void ResolveItem(SchemeItem it)
        {
            it.Cursors = new Dictionary<string, string>();
            int miss = 0;
            for (int i = 0; i < Roles.All.Length; i++)
            {
                string rn = Roles.All[i].Name;
                string raw = "";
                it.RawCursors.TryGetValue(rn, out raw);
                string res = ResolveRaw(raw, it.Type, it.PackFolder);
                it.Cursors[rn] = res;
                if (string.IsNullOrEmpty(res) || !File.Exists(res)) miss++;
            }
            it.MissingCount = miss;
        }

        public static List<SchemeItem> LoadAllSchemes(string dataDir)
        {
            List<SchemeItem> system = new List<SchemeItem>();
            List<SchemeItem> imported = new List<SchemeItem>();
            List<SchemeItem> local = new List<SchemeItem>();
            AppPaths.DataDir = dataDir;

            Dictionary<string, string> sysSchemes = RegistryUtil.ListSystemSchemes();
            List<string> sysNames = new List<string>(sysSchemes.Keys);
            sysNames.Sort(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < sysNames.Count; i++)
            {
                string name = sysNames[i];
                SchemeItem it = new SchemeItem();
                it.Type = "system"; it.Name = name; it.Key = "system::" + name;
                string[] parts = sysSchemes[name].Split(',');
                for (int r = 0; r < Roles.All.Length; r++)
                {
                    string rn = Roles.All[r].Name;
                    it.RawCursors[rn] = r < parts.Length ? parts[r].Trim() : "";
                }
                ResolveItem(it);
                system.Add(it);
            }

            // local schemes
            string localFile = Path.Combine(dataDir, "local_schemes.json");
            if (File.Exists(localFile))
            {
                try
                {
                    Dictionary<string, object> root = JsonUtil.ParseObject(File.ReadAllText(localFile, Encoding.UTF8));
                    object[] arr = JsonUtil.GetArray(root, "schemes");
                    for (int i = 0; i < arr.Length; i++)
                    {
                        Dictionary<string, object> sd = arr[i] as Dictionary<string, object>;
                        if (sd == null) continue;
                        string name = JsonUtil.GetStr(sd, "name", "").Trim();
                        if (name.Length == 0) continue;
                        SchemeItem it = new SchemeItem();
                        it.Type = "local"; it.Name = name; it.Key = "local::" + name;
                        Dictionary<string, object> cur = JsonUtil.GetDict(sd, "cursors");
                        for (int r = 0; r < Roles.All.Length; r++)
                        {
                            string rn = Roles.All[r].Name;
                            it.RawCursors[rn] = JsonUtil.GetStr(cur, rn, "");
                        }
                        ResolveItem(it);
                        local.Add(it);
                    }
                }
                catch { }
            }

            // imported packs
            string packsFile = Path.Combine(dataDir, "packs_index.json");
            if (File.Exists(packsFile))
            {
                try
                {
                    Dictionary<string, object> root = JsonUtil.ParseObject(File.ReadAllText(packsFile, Encoding.UTF8));
                    object[] packs = JsonUtil.GetArray(root, "packs");
                    for (int p = 0; p < packs.Length; p++)
                    {
                        Dictionary<string, object> pd = packs[p] as Dictionary<string, object>;
                        if (pd == null) continue;
                        string pf = JsonUtil.GetStr(pd, "pack_folder", "");
                        if (pf.Length == 0) continue;
                        object[] schemes = JsonUtil.GetArray(pd, "schemes");
                        for (int s = 0; s < schemes.Length; s++)
                        {
                            Dictionary<string, object> sd = schemes[s] as Dictionary<string, object>;
                            if (sd == null) continue;
                            string name = JsonUtil.GetStr(sd, "name", "").Trim();
                            if (name.Length == 0) continue;
                            SchemeItem it = new SchemeItem();
                            it.Type = "import"; it.Name = name; it.PackFolder = pf;
                            it.Key = "import::" + pf + "::" + name;
                            Dictionary<string, object> cur = JsonUtil.GetDict(sd, "cursors");
                            for (int r = 0; r < Roles.All.Length; r++)
                            {
                                string rn = Roles.All[r].Name;
                                it.RawCursors[rn] = JsonUtil.GetStr(cur, rn, "");
                            }
                            ResolveItem(it);
                            imported.Add(it);
                        }
                    }
                }
                catch { }
            }

            system.Sort(delegate(SchemeItem a, SchemeItem b) { return StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name); });
            imported.Sort(delegate(SchemeItem a, SchemeItem b) { return StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name); });
            local.Sort(delegate(SchemeItem a, SchemeItem b) { return StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name); });
            List<SchemeItem> all = new List<SchemeItem>();
            all.AddRange(system); all.AddRange(imported); all.AddRange(local);
            return all;
        }

        public static string FindCurrentKey(List<SchemeItem> items, Dictionary<string, string> current)
        {
            for (int i = 0; i < items.Count; i++)
            {
                SchemeItem it = items[i];
                bool match = true;
                for (int r = 0; r < Roles.All.Length; r++)
                {
                    string rn = Roles.All[r].Name;
                    string a = it.Cursors.ContainsKey(rn) ? NormalizePathForCompare(it.Cursors[rn]) : "";
                    string b = current.ContainsKey(rn) ? NormalizePathForCompare(current[rn]) : "";
                    if (a != b) { match = false; break; }
                }
                if (match) return it.Key;
            }
            return null;
        }

        public static void EnsureOriginalBackup(string dataDir)
        {
            string file = Path.Combine(dataDir, "original_cursors.json");
            if (File.Exists(file)) return;
            try
            {
                Directory.CreateDirectory(dataDir);
                Dictionary<string, string> cur = RegistryUtil.ReadCurrent();
                Dictionary<string, object> root = new Dictionary<string, object>();
                root["saved_at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                root["note"] = "首次运行/首次切换前的系统指针备份";
                Dictionary<string, object> c = new Dictionary<string, object>();
                for (int i = 0; i < Roles.All.Length; i++)
                {
                    string rn = Roles.All[i].Name;
                    c[rn] = cur.ContainsKey(rn) ? cur[rn] : "";
                }
                root["cursors"] = c;
                File.WriteAllText(file, JsonUtil.Serialize(root), new UTF8Encoding(false));
            }
            catch { }
        }

        public static bool ApplyItem(SchemeItem it, string dataDir)
        {
            try
            {
                EnsureOriginalBackup(dataDir);
                RegistryUtil.WriteCursors(it.Cursors);
                return true;
            }
            catch { return false; }
        }

        public static bool RestoreOriginal(string dataDir)
        {
            try
            {
                string file = Path.Combine(dataDir, "original_cursors.json");
                if (!File.Exists(file)) return false;
                Dictionary<string, object> root = JsonUtil.ParseObject(File.ReadAllText(file, Encoding.UTF8));
                Dictionary<string, object> c = JsonUtil.GetDict(root, "cursors");
                Dictionary<string, string> d = new Dictionary<string, string>();
                for (int i = 0; i < Roles.All.Length; i++)
                {
                    string rn = Roles.All[i].Name;
                    d[rn] = JsonUtil.GetStr(c, rn, "");
                }
                RegistryUtil.WriteCursors(d);
                return true;
            }
            catch { return false; }
        }

        public static bool ApplySystemDefault()
        {
            try
            {
                RegistryUtil.WriteCursors(MakeDefaultCursors());
                return true;
            }
            catch { return false; }
        }

        public static string NextLocalName(string dataDir)
        {
            string baseName = "我的方案";
            HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string file = Path.Combine(dataDir, "local_schemes.json");
            if (File.Exists(file))
            {
                try
                {
                    Dictionary<string, object> root = JsonUtil.ParseObject(File.ReadAllText(file, Encoding.UTF8));
                    object[] arr = JsonUtil.GetArray(root, "schemes");
                    for (int i = 0; i < arr.Length; i++)
                    {
                        Dictionary<string, object> sd = arr[i] as Dictionary<string, object>;
                        if (sd != null) used.Add(JsonUtil.GetStr(sd, "name", ""));
                    }
                }
                catch { }
            }
            string name = baseName;
            int n = 2;
            while (used.Contains(name)) { name = baseName + " " + n.ToString(); n++; }
            return name;
        }

        public static string SaveCurrentAsLocal(string dataDir)
        {
            return SaveCurrentAsLocal(dataDir, null);
        }

        public static string SaveCurrentAsLocal(string dataDir, string desiredName)
        {
            try
            {
                Directory.CreateDirectory(dataDir);
                string name = NextLocalName(dataDir);
                if (!string.IsNullOrEmpty(desiredName) && desiredName.Trim().Length > 0)
                {
                    name = desiredName.Trim().Replace("::", "_");
                    HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    string lf = Path.Combine(dataDir, "local_schemes.json");
                    if (File.Exists(lf))
                    {
                        try
                        {
                            Dictionary<string, object> lroot = JsonUtil.ParseObject(File.ReadAllText(lf, Encoding.UTF8));
                            object[] larr = JsonUtil.GetArray(lroot, "schemes");
                            for (int i = 0; i < larr.Length; i++)
                            {
                                Dictionary<string, object> lsd = larr[i] as Dictionary<string, object>;
                                if (lsd != null) used.Add(JsonUtil.GetStr(lsd, "name", ""));
                            }
                        }
                        catch { }
                    }
                    string baseName2 = name;
                    int idx2 = 2;
                    while (used.Contains(name)) { name = baseName2 + " " + idx2.ToString(); idx2++; }
                }
                string folder = Path.Combine(dataDir, "local_files", name);
                Directory.CreateDirectory(folder);
                Dictionary<string, string> cur = RegistryUtil.ReadCurrent();
                Dictionary<string, object> cursors = new Dictionary<string, object>();
                string sysDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Cursors");
                string sysNorm = sysDir.Replace('/', '\\').TrimEnd('\\').ToLowerInvariant() + "\\";
                for (int i = 0; i < Roles.All.Length; i++)
                {
                    string rn = Roles.All[i].Name;
                    string raw = cur.ContainsKey(rn) ? cur[rn] : "";
                    string res = ResolveRaw(raw, "system", null);
                    string stored = raw;
                    if (!string.IsNullOrEmpty(res) && File.Exists(res))
                    {
                        string full = Path.GetFullPath(res);
                        string lower = full.ToLowerInvariant();
                        bool isAero = lower.StartsWith(sysNorm) && Array.IndexOf(DefaultAeroFiles, Path.GetFileName(full).ToLowerInvariant()) >= 0;
                        if (!isAero)
                        {
                            string ext = Path.GetExtension(full);
                            string dst = Path.Combine(folder, rn + "_" + Roles.All[i].Zh + ext);
                            File.Copy(full, dst, true);
                            stored = dst;
                        }
                        else stored = raw;
                    }
                    cursors[rn] = stored;
                }

                string file = Path.Combine(dataDir, "local_schemes.json");
                Dictionary<string, object> root;
                if (File.Exists(file)) root = JsonUtil.ParseObject(File.ReadAllText(file, Encoding.UTF8));
                else root = new Dictionary<string, object>();
                object[] oldArr = JsonUtil.GetArray(root, "schemes");
                List<object> list = new List<object>();
                for (int i = 0; i < oldArr.Length; i++) list.Add(oldArr[i]);
                Dictionary<string, object> sd = new Dictionary<string, object>();
                sd["name"] = name;
                sd["cursors"] = cursors;
                list.Add(sd);
                root["updated"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                root["schemes"] = list.ToArray();
                File.WriteAllText(file, JsonUtil.Serialize(root), new UTF8Encoding(false));
                return name;
            }
            catch { return null; }
        }

        public static bool DeleteScheme(SchemeItem it, string dataDir)
        {
            try
            {
                if (it.Type == "system")
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RegistryUtil.SchemesKey, true))
                    {
                        if (k == null) return false;
                        k.DeleteValue(it.Name, false);
                        return true;
                    }
                }
                if (it.Type == "local")
                {
                    string file = Path.Combine(dataDir, "local_schemes.json");
                    if (!File.Exists(file)) return false;
                    Dictionary<string, object> root = JsonUtil.ParseObject(File.ReadAllText(file, Encoding.UTF8));
                    object[] arr = JsonUtil.GetArray(root, "schemes");
                    List<object> list = new List<object>();
                    for (int i = 0; i < arr.Length; i++)
                    {
                        Dictionary<string, object> sd = arr[i] as Dictionary<string, object>;
                        if (sd == null) continue;
                        if (JsonUtil.GetStr(sd, "name", "") != it.Name) list.Add(sd);
                    }
                    root["schemes"] = list.ToArray();
                    root["updated"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    File.WriteAllText(file, JsonUtil.Serialize(root), new UTF8Encoding(false));
                    try { string folder = Path.Combine(dataDir, "local_files", it.Name); if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch { }
                    return true;
                }
                if (it.Type == "import")
                {
                    string file = Path.Combine(dataDir, "packs_index.json");
                    if (!File.Exists(file)) return false;
                    Dictionary<string, object> root = JsonUtil.ParseObject(File.ReadAllText(file, Encoding.UTF8));
                    object[] packs = JsonUtil.GetArray(root, "packs");
                    List<object> newPacks = new List<object>();
                    for (int p = 0; p < packs.Length; p++)
                    {
                        Dictionary<string, object> pd = packs[p] as Dictionary<string, object>;
                        if (pd == null) continue;
                        string pf = JsonUtil.GetStr(pd, "pack_folder", "");
                        if (pf != it.PackFolder) { newPacks.Add(pd); continue; }
                        object[] schemes = JsonUtil.GetArray(pd, "schemes");
                        List<object> kept = new List<object>();
                        for (int s = 0; s < schemes.Length; s++)
                        {
                            Dictionary<string, object> sd = schemes[s] as Dictionary<string, object>;
                            if (sd == null) continue;
                            if (JsonUtil.GetStr(sd, "name", "") != it.Name) kept.Add(sd);
                        }
                        if (kept.Count > 0)
                        {
                            pd["schemes"] = kept.ToArray();
                            newPacks.Add(pd);
                        }
                    }
                    root["packs"] = newPacks.ToArray();
                    File.WriteAllText(file, JsonUtil.Serialize(root), new UTF8Encoding(false));
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static string SanitizeName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "pack";
            char[] bad = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (Array.IndexOf(bad, c) >= 0) sb.Append('_'); else sb.Append(c);
            }
            string r = sb.ToString().Trim();
            return r.Length == 0 ? "pack" : r;
        }

        private static string ReadTextAutoEncoding(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
            if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return Encoding.UTF8.GetString(b, 3, b.Length - 3);
            try { return new UTF8Encoding(false, true).GetString(b); }
            catch { return Encoding.Default.GetString(b); }
        }

        private static string ParseInfSchemeName(string infPath, string fallback)
        {
            try
            {
                string txt = ReadTextAutoEncoding(infPath);
                MatchCollection ms = Regex.Matches(txt, "(?im)^\\s*([A-Za-z0-9_\\[\\]\\. ]+)\\s*=\\s*\"([^\"]+)\"");
                for (int i = 0; i < ms.Count; i++)
                {
                    string key = ms[i].Groups[1].Value.Trim();
                    string val = ms[i].Groups[2].Value.Trim();
                    if (key.IndexOf("SCHEME_NAME", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        key.IndexOf("SCHEMENAME", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        key.Equals("Name", StringComparison.OrdinalIgnoreCase) ||
                        key.Equals("方案名称", StringComparison.OrdinalIgnoreCase))
                    {
                        if (val.Length > 0 && val.IndexOf('%') < 0) return val;
                    }
                }
            }
            catch { }
            return fallback;
        }

        private static Dictionary<string, string[]> RoleKeywords()
        {
            Dictionary<string, string[]> map = new Dictionary<string, string[]>();
            map["Arrow"] = new string[] { "正常选择", "正常", "点击", "normal", "arrow", "pointer", "aero_arrow", "默认" };
            map["Help"] = new string[] { "帮助", "help", "ayuda", "aero_help" };
            map["AppStarting"] = new string[] { "后台运行", "working", "work", "后台", "aero_work" };
            map["Wait"] = new string[] { "忙", "busy", "wait", "ocupado", "aero_busy" };
            map["Crosshair"] = new string[] { "精确", "precision", "prec", "cross", "aero_cross" };
            map["IBeam"] = new string[] { "文本", "text", "texto", "beam", "aero_text" };
            map["NWPen"] = new string[] { "手写", "handwrit", "handw", "pen", "lapiz", "aero_pen" };
            map["No"] = new string[] { "不可用", "unavail", "unav", "no disponible", "no valido", "aero_unavail" };
            map["SizeNS"] = new string[] { "垂直", "vertical", "vert", "aero_ns", "_ns" };
            map["SizeWE"] = new string[] { "水平", "horizontal", "horz", "aero_ew", "_ew" };
            map["SizeNWSE"] = new string[] { "对角调整1", "沿对角线调整大小1", "diagonal resize 1", "diag1", "dgn1", "nwse", "diag", "aero_nwse" };
            map["SizeNESW"] = new string[] { "对角调整2", "沿对角线调整大小2", "diagonal resize 2", "diag2", "dgn2", "nesw", "aero_nesw" };
            map["SizeAll"] = new string[] { "移动", "move", "mover", "aero_move" };
            map["UpArrow"] = new string[] { "候选", "alternate", "alternativo", "alt", "up", "aero_up" };
            map["Hand"] = new string[] { "链接", "link", "aero_link" };
            map["Pin"] = new string[] { "位置", "pin", "loc", "aero_pin" };
            map["Person"] = new string[] { "个人", "person", "aero_person" };
            return map;
        }

        private static string MatchRole(string filename, Dictionary<string, string[]> keywordMap, HashSet<string> usedRoles)
        {
            string low = filename.ToLowerInvariant();
            string bestRole = null;
            int bestScore = 0;
            foreach (KeyValuePair<string, string[]> kv in keywordMap)
            {
                if (usedRoles.Contains(kv.Key)) continue;
                for (int i = 0; i < kv.Value.Length; i++)
                {
                    string kw = kv.Value[i];
                    if (low.IndexOf(kw) >= 0)
                    {
                        int score = kw.Length * 10 - i;
                        if (score > bestScore) { bestScore = score; bestRole = kv.Key; }
                    }
                }
            }
            return bestRole;
        }

        public static string ImportPackage(string path, string dataDir)
        {
            try
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext != ".zip" && ext != ".inf" && ext != ".theme")
                    throw new Exception("仅支持 ZIP / INF / THEME");
                string baseName = Path.GetFileNameWithoutExtension(path);
                string folder = DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + SanitizeName(baseName);
                string packDir = Path.Combine(dataDir, "imported_packs", folder);
                Directory.CreateDirectory(packDir);

                if (ext == ".zip")
                {
                    ZipFile.ExtractToDirectory(path, packDir);
                }
                else
                {
                    string srcDir = Path.GetDirectoryName(Path.GetFullPath(path));
                    string srcRoot = Path.GetFullPath(srcDir).TrimEnd('\\') + "\\";
                    string[] files = Directory.GetFiles(srcDir, "*.*", SearchOption.AllDirectories);
                    for (int i = 0; i < files.Length; i++)
                    {
                        string e = Path.GetExtension(files[i]).ToLowerInvariant();
                        if (e != ".cur" && e != ".ani" && e != ".inf" && e != ".theme") continue;
                        string full = Path.GetFullPath(files[i]);
                        string rel = full.StartsWith(srcRoot, StringComparison.OrdinalIgnoreCase) ? full.Substring(srcRoot.Length) : Path.GetFileName(full);
                        string dst = Path.Combine(packDir, rel);
                        string ddir = Path.GetDirectoryName(dst);
                        if (!Directory.Exists(ddir)) Directory.CreateDirectory(ddir);
                        File.Copy(files[i], dst, true);
                    }
                }

                string schemeName = baseName;
                Dictionary<string, string> matchedFiles = new Dictionary<string, string>();
                HashSet<string> usedRoles = new HashSet<string>();
                bool manifestLoaded = false;
                object[] manifestSchemes = null;
                string manifestDir = "";
                string[] manifests = Directory.GetFiles(packDir, "manifest.json", SearchOption.AllDirectories);
                if (manifests.Length > 0)
                {
                    try
                    {
                        Dictionary<string, object> mroot = JsonUtil.ParseObject(File.ReadAllText(manifests[0], Encoding.UTF8));
                        object[] mschemes = JsonUtil.GetArray(mroot, "schemes");
                        if (mschemes.Length > 0)
                        {
                            manifestSchemes = mschemes;
                            manifestDir = Path.GetDirectoryName(Path.GetFullPath(manifests[0]));
                            Dictionary<string, object> ms = mschemes[0] as Dictionary<string, object>;
                            if (ms != null)
                            {
                                string mn = JsonUtil.GetStr(ms, "name", "").Trim();
                                if (mn.Length > 0) schemeName = mn;
                                Dictionary<string, object> mc = JsonUtil.GetDict(ms, "cursors");
                                string mdir = Path.GetDirectoryName(Path.GetFullPath(manifests[0]));
                                for (int r = 0; r < Roles.All.Length; r++)
                                {
                                    string rn = Roles.All[r].Name;
                                    string raw = JsonUtil.GetStr(mc, rn, "").Trim();
                                    if (raw.Length == 0 || raw.StartsWith("%", StringComparison.OrdinalIgnoreCase)) continue;
                                    string rel = raw.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                                    string full = Path.IsPathRooted(rel) ? rel : Path.Combine(mdir, rel);
                                    if (File.Exists(full))
                                    {
                                        matchedFiles[rn] = full;
                                        usedRoles.Add(rn);
                                    }
                                }
                                manifestLoaded = true;
                            }
                        }
                    }
                    catch { }
                }

                string[] infs = Directory.GetFiles(packDir, "*.inf", SearchOption.AllDirectories);
                string[] themes = Directory.GetFiles(packDir, "*.theme", SearchOption.AllDirectories);
                if (!manifestLoaded)
                {
                    if (infs.Length > 0) schemeName = ParseInfSchemeName(infs[0], baseName);
                    else if (themes.Length > 0) schemeName = ParseInfSchemeName(themes[0], baseName);
                }

                List<string> cursorFiles = new List<string>();
                string[] allFiles = Directory.GetFiles(packDir, "*.*", SearchOption.AllDirectories);
                for (int i = 0; i < allFiles.Length; i++)
                {
                    string e = Path.GetExtension(allFiles[i]).ToLowerInvariant();
                    if (e == ".cur" || e == ".ani") cursorFiles.Add(allFiles[i]);
                }
                Dictionary<string, string[]> kw = RoleKeywords();
                // 先按文件名匹配，优先中文/明确关键词；manifest 已明确映射的槽位优先保留
                for (int pass = 0; pass < 2; pass++)
                {
                    bool added = false;
                    for (int i = 0; i < cursorFiles.Count; i++)
                    {
                        string fn = Path.GetFileNameWithoutExtension(cursorFiles[i]);
                        string role = MatchRole(fn, kw, usedRoles);
                        if (role != null && !matchedFiles.ContainsKey(role))
                        {
                            usedRoles.Add(role);
                            matchedFiles[role] = cursorFiles[i];
                            added = true;
                        }
                    }
                    if (!manifestLoaded && matchedFiles.Count > 0) break;
                    if (!added) break;
                }
                if (!matchedFiles.ContainsKey("Arrow") && cursorFiles.Count > 0) matchedFiles["Arrow"] = cursorFiles[0];

                string filesDir = Path.Combine(packDir, "files");
                Directory.CreateDirectory(filesDir);
                Dictionary<string, string> defaults = MakeDefaultCursors();
                if (manifestLoaded && manifestSchemes != null && manifestSchemes.Length > 0)
                {
                    Dictionary<string, string> copied = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    HashSet<string> usedBn = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    List<object> schemeList = new List<object>();
                    string firstSchemeName = null;
                    for (int si = 0; si < manifestSchemes.Length; si++)
                    {
                        Dictionary<string, object> ms = manifestSchemes[si] as Dictionary<string, object>;
                        if (ms == null) continue;
                        string sn = JsonUtil.GetStr(ms, "name", "").Trim();
                        if (sn.Length == 0) sn = (si == 0 ? schemeName : "scheme_" + (si + 1));
                        if (firstSchemeName == null) firstSchemeName = sn;
                        Dictionary<string, object> mc = JsonUtil.GetDict(ms, "cursors");
                        Dictionary<string, object> curOut = new Dictionary<string, object>();
                        for (int r = 0; r < Roles.All.Length; r++)
                        {
                            string rn = Roles.All[r].Name;
                            string raw = JsonUtil.GetStr(mc, rn, "").Trim();
                            if (raw.Length == 0 || raw.StartsWith("%", StringComparison.OrdinalIgnoreCase))
                            {
                                curOut[rn] = defaults.ContainsKey(rn) ? defaults[rn] : "";
                                continue;
                            }
                            string rel = raw.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                            string full = Path.IsPathRooted(rel) ? rel : Path.Combine(manifestDir, rel);
                            if (!File.Exists(full))
                            {
                                curOut[rn] = defaults.ContainsKey(rn) ? defaults[rn] : "";
                                continue;
                            }
                            string dstRel;
                            if (!copied.TryGetValue(full, out dstRel))
                            {
                                string bn = Path.GetFileName(full);
                                if (usedBn.Contains(bn))
                                {
                                    int idx = 2;
                                    string stem = Path.GetFileNameWithoutExtension(bn);
                                    string extn = Path.GetExtension(bn);
                                    while (usedBn.Contains(stem + "_" + idx + extn)) idx++;
                                    bn = stem + "_" + idx + extn;
                                }
                                usedBn.Add(bn);
                                string dstFull = Path.Combine(filesDir, bn);
                                if (!string.Equals(Path.GetFullPath(full), Path.GetFullPath(dstFull), StringComparison.OrdinalIgnoreCase))
                                    File.Copy(full, dstFull, true);
                                dstRel = "files\\" + bn;
                                copied[full] = dstRel;
                            }
                            curOut[rn] = dstRel;
                        }
                        Dictionary<string, object> sc = new Dictionary<string, object>();
                        sc["name"] = sn;
                        sc["cursors"] = curOut;
                        schemeList.Add(sc);
                    }
                    if (schemeList.Count > 0)
                    {
                        string idxFile = Path.Combine(dataDir, "packs_index.json");
                        Dictionary<string, object> idxRoot = LoadJsonFile(idxFile);
                        object[] oldPacks2 = JsonUtil.GetArray(idxRoot, "packs");
                        List<object> packs2 = new List<object>();
                        for (int i = 0; i < oldPacks2.Length; i++) packs2.Add(oldPacks2[i]);
                        Dictionary<string, object> pk = new Dictionary<string, object>();
                        pk["pack_folder"] = folder;
                        pk["source_zip"] = Path.GetFileName(path);
                        pk["imported_at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                        pk["schemes"] = schemeList.ToArray();
                        packs2.Add(pk);
                        idxRoot["packs"] = packs2.ToArray();
                        SaveJsonFile(idxFile, idxRoot);
                        return "import::" + folder + "::" + (firstSchemeName ?? schemeName);
                    }
                }
                Dictionary<string, object> cursors = new Dictionary<string, object>();
                HashSet<string> usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < Roles.All.Length; i++)
                {
                    string rn = Roles.All[i].Name;
                    string src = "";
                    matchedFiles.TryGetValue(rn, out src);
                    if (!string.IsNullOrEmpty(src) && File.Exists(src))
                    {
                        string bn = Path.GetFileName(src);
                        if (usedNames.Contains(bn))
                            bn = Guid.NewGuid().ToString("N").Substring(0, 6) + "_" + bn;
                        usedNames.Add(bn);
                        File.Copy(src, Path.Combine(filesDir, bn), true);
                        cursors[rn] = "files\\" + bn;
                    }
                    else
                    {
                        string def = defaults.ContainsKey(rn) ? defaults[rn] : "";
                        cursors[rn] = def;
                    }
                }

                string indexFile = Path.Combine(dataDir, "packs_index.json");
                Dictionary<string, object> root;
                if (File.Exists(indexFile)) root = JsonUtil.ParseObject(File.ReadAllText(indexFile, Encoding.UTF8));
                else root = new Dictionary<string, object>();
                object[] oldPacks = JsonUtil.GetArray(root, "packs");
                List<object> packs = new List<object>();
                for (int i = 0; i < oldPacks.Length; i++) packs.Add(oldPacks[i]);
                Dictionary<string, object> pack = new Dictionary<string, object>();
                pack["pack_folder"] = folder;
                pack["source_zip"] = Path.GetFileName(path);
                pack["imported_at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                Dictionary<string, object> scheme = new Dictionary<string, object>();
                scheme["name"] = schemeName;
                scheme["cursors"] = cursors;
                pack["schemes"] = new object[] { scheme };
                packs.Add(pack);
                root["packs"] = packs.ToArray();
                File.WriteAllText(indexFile, JsonUtil.Serialize(root), new UTF8Encoding(false));
                return "import::" + folder + "::" + schemeName;
            }
            catch { return null; }
        }

private static Dictionary<string, object> LoadJsonFile(string file)
        {
            try
            {
                if (File.Exists(file)) return JsonUtil.ParseObject(File.ReadAllText(file, Encoding.UTF8));
            }
            catch { }
            return new Dictionary<string, object>();
        }

        private static void SaveJsonFile(string file, Dictionary<string, object> root)
        {
            File.WriteAllText(file, JsonUtil.Serialize(root), new UTF8Encoding(false));
        }

        private static bool IsStandardAeroRaw(string raw)
        {
            string low = (raw ?? "").Replace('/', '\\').Trim().ToLowerInvariant();
            if (low.Length == 0) return false;
            string fn = Path.GetFileName(low);
            if (Array.IndexOf(DefaultAeroFiles, fn) < 0) return false;
            return low.IndexOf("%systemroot%\\cursors\\") >= 0 || low.IndexOf("\\windows\\cursors\\") >= 0;
        }

        private static string SchemeOriginalsFile(string dataDir)
        {
            return Path.Combine(dataDir, "scheme_originals.json");
        }

        public static Dictionary<string, string> GetSchemeOriginal(SchemeItem it, string dataDir)
        {
            Dictionary<string, string> outD = new Dictionary<string, string>();
            try
            {
                Dictionary<string, object> root = LoadJsonFile(SchemeOriginalsFile(dataDir));
                Dictionary<string, object> one = null;
                object v;
                if (root.TryGetValue(it.Key, out v)) one = v as Dictionary<string, object>;
                if (one == null) return outD;
                for (int i = 0; i < Roles.All.Length; i++)
                {
                    string rn = Roles.All[i].Name;
                    outD[rn] = JsonUtil.GetStr(one, rn, "");
                }
            }
            catch { }
            return outD;
        }

        public static void RememberSchemeOriginal(SchemeItem it, string dataDir)
        {
            try
            {
                Directory.CreateDirectory(dataDir);
                Dictionary<string, object> root = LoadJsonFile(SchemeOriginalsFile(dataDir));
                if (root.ContainsKey(it.Key)) return;
                Dictionary<string, object> one = new Dictionary<string, object>();
                for (int i = 0; i < Roles.All.Length; i++)
                {
                    string rn = Roles.All[i].Name;
                    one[rn] = it.RawCursors.ContainsKey(rn) ? (it.RawCursors[rn] ?? "") : "";
                }
                root[it.Key] = one;
                SaveJsonFile(SchemeOriginalsFile(dataDir), root);
            }
            catch { }
        }

        private static void RenameSchemeOriginalKey(string oldKey, string newKey, string dataDir)
        {
            try
            {
                Dictionary<string, object> root = LoadJsonFile(SchemeOriginalsFile(dataDir));
                if (!root.ContainsKey(oldKey)) return;
                object v = root[oldKey];
                root.Remove(oldKey);
                root[newKey] = v;
                SaveJsonFile(SchemeOriginalsFile(dataDir), root);
            }
            catch { }
        }

        private static bool SaveLocalCursorRaw(string dataDir, string schemeName, string role, string raw)
        {
            try
            {
                string file = Path.Combine(dataDir, "local_schemes.json");
                Dictionary<string, object> root = LoadJsonFile(file);
                object[] arr = JsonUtil.GetArray(root, "schemes");
                bool found = false;
                for (int i = 0; i < arr.Length; i++)
                {
                    Dictionary<string, object> sd = arr[i] as Dictionary<string, object>;
                    if (sd == null) continue;
                    if (JsonUtil.GetStr(sd, "name", "") != schemeName) continue;
                    Dictionary<string, object> cur = JsonUtil.GetDict(sd, "cursors");
                    cur[role] = raw;
                    sd["cursors"] = cur;
                    found = true;
                    break;
                }
                if (!found) return false;
                root["updated"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                SaveJsonFile(file, root);
                return true;
            }
            catch { return false; }
        }

        private static bool SaveImportCursorRaw(string dataDir, string packFolder, string schemeName, string role, string raw)
        {
            try
            {
                string file = Path.Combine(dataDir, "packs_index.json");
                Dictionary<string, object> root = LoadJsonFile(file);
                object[] packs = JsonUtil.GetArray(root, "packs");
                for (int p = 0; p < packs.Length; p++)
                {
                    Dictionary<string, object> pd = packs[p] as Dictionary<string, object>;
                    if (pd == null || JsonUtil.GetStr(pd, "pack_folder", "") != packFolder) continue;
                    object[] schemes = JsonUtil.GetArray(pd, "schemes");
                    for (int s = 0; s < schemes.Length; s++)
                    {
                        Dictionary<string, object> sd = schemes[s] as Dictionary<string, object>;
                        if (sd == null || JsonUtil.GetStr(sd, "name", "") != schemeName) continue;
                        Dictionary<string, object> cur = JsonUtil.GetDict(sd, "cursors");
                        cur[role] = raw;
                        sd["cursors"] = cur;
                        SaveJsonFile(file, root);
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        public static string CopyCursorForLocal(SchemeItem it, string role, string sourcePath, string dataDir)
        {
            try
            {
                string folder = Path.Combine(dataDir, "local_files", it.Name);
                Directory.CreateDirectory(folder);
                string ext = Path.GetExtension(sourcePath);
                if (string.IsNullOrEmpty(ext)) ext = ".cur";
                string zh = role;
                for (int i = 0; i < Roles.All.Length; i++) if (Roles.All[i].Name == role) { zh = Roles.All[i].Zh; break; }
                string dst = Path.Combine(folder, role + "_" + zh + ext);
                if (!string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(dst), StringComparison.OrdinalIgnoreCase))
                    File.Copy(sourcePath, dst, true);
                return dst;
            }
            catch { return sourcePath; }
        }

        public static string CopyCursorForImport(SchemeItem it, string sourcePath, string dataDir)
        {
            try
            {
                string filesDir = Path.Combine(dataDir, "imported_packs", it.PackFolder, "files");
                Directory.CreateDirectory(filesDir);
                string hash;
                using (System.Security.Cryptography.SHA1 sha = System.Security.Cryptography.SHA1.Create())
                {
                    byte[] hb = sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(sourcePath).ToLowerInvariant()));
                    StringBuilder sb = new StringBuilder();
                    for (int i = 0; i < 4 && i < hb.Length; i++) sb.Append(hb[i].ToString("x2"));
                    hash = sb.ToString();
                }
                string bn = hash + "_" + SanitizeName(Path.GetFileName(sourcePath));
                string dst = Path.Combine(filesDir, bn);
                if (!string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(dst), StringComparison.OrdinalIgnoreCase))
                    File.Copy(sourcePath, dst, true);
                return "files\\" + bn;
            }
            catch { return sourcePath; }
        }

        public static bool ModifySlot(SchemeItem it, string role, string newRaw, string dataDir)
        {
            if (it == null || string.IsNullOrEmpty(role)) return false;
            RememberSchemeOriginal(it, dataDir);
            it.RawCursors[role] = newRaw ?? "";
            ResolveItem(it);
            if (it.Type == "local")
                return SaveLocalCursorRaw(dataDir, it.Name, role, newRaw ?? "");
            if (it.Type == "import")
                return SaveImportCursorRaw(dataDir, it.PackFolder, it.Name, role, newRaw ?? "");
            if (it.Type == "system")
            {
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RegistryUtil.SchemesKey, true))
                    {
                        if (k == null) return false;
                        object val = k.GetValue(it.Name);
                        if (val == null) return false;
                        string[] parts = Convert.ToString(val).Split(',');
                        int idx = -1;
                        for (int i = 0; i < Roles.All.Length; i++) if (Roles.All[i].Name == role) { idx = i; break; }
                        if (idx < 0) return false;
                        if (parts.Length <= idx)
                        {
                            Array.Resize(ref parts, Roles.All.Length);
                        }
                        parts[idx] = newRaw ?? "";
                        k.SetValue(it.Name, string.Join(",", parts), RegistryValueKind.ExpandString);
                        return true;
                    }
                }
                catch { return false; }
            }
            return false;
        }

        public static bool RenameScheme(SchemeItem it, string newName, string dataDir)
        {
            if (it == null || string.IsNullOrEmpty(newName)) return false;
            newName = newName.Trim().Replace("::", "_");
            if (newName.Length == 0 || newName == it.Name) return false;
            string oldKey = it.Key;
            try
            {
                if (it.Type == "local")
                {
                    string file = Path.Combine(dataDir, "local_schemes.json");
                    Dictionary<string, object> root = LoadJsonFile(file);
                    object[] arr = JsonUtil.GetArray(root, "schemes");
                    bool found = false;
                    string oldDir = Path.Combine(dataDir, "local_files", it.Name);
                    string newDir = Path.Combine(dataDir, "local_files", newName);
                    bool renamedDir = false;
                    if (Directory.Exists(oldDir) && !string.Equals(oldDir, newDir, StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            if (Directory.Exists(newDir)) Directory.Delete(newDir, true);
                            Directory.Move(oldDir, newDir);
                            renamedDir = true;
                        }
                        catch { }
                    }
                    for (int i = 0; i < arr.Length; i++)
                    {
                        Dictionary<string, object> sd = arr[i] as Dictionary<string, object>;
                        if (sd == null || JsonUtil.GetStr(sd, "name", "") != it.Name) continue;
                        sd["name"] = newName;
                        Dictionary<string, object> cur = JsonUtil.GetDict(sd, "cursors");
                        if (renamedDir)
                        {
                            List<string> keys = new List<string>(cur.Keys);
                            for (int q = 0; q < keys.Count; q++)
                            {
                                string v = Convert.ToString(cur[keys[q]] ?? "");
                                if (v.StartsWith(oldDir, StringComparison.OrdinalIgnoreCase))
                                {
                                    cur[keys[q]] = newDir + v.Substring(oldDir.Length);
                                }
                            }
                            sd["cursors"] = cur;
                        }
                        found = true;
                        break;
                    }
                    if (!found) return false;
                    root["updated"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    SaveJsonFile(file, root);
                }
                else if (it.Type == "import")
                {
                    string file = Path.Combine(dataDir, "packs_index.json");
                    Dictionary<string, object> root = LoadJsonFile(file);
                    object[] packs = JsonUtil.GetArray(root, "packs");
                    bool found = false;
                    for (int p = 0; p < packs.Length && !found; p++)
                    {
                        Dictionary<string, object> pd = packs[p] as Dictionary<string, object>;
                        if (pd == null || JsonUtil.GetStr(pd, "pack_folder", "") != it.PackFolder) continue;
                        object[] schemes = JsonUtil.GetArray(pd, "schemes");
                        for (int s = 0; s < schemes.Length; s++)
                        {
                            Dictionary<string, object> sd = schemes[s] as Dictionary<string, object>;
                            if (sd == null || JsonUtil.GetStr(sd, "name", "") != it.Name) continue;
                            sd["name"] = newName;
                            found = true;
                            break;
                        }
                    }
                    if (!found) return false;
                    SaveJsonFile(file, root);
                }
                else if (it.Type == "system")
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RegistryUtil.SchemesKey, true))
                    {
                        if (k == null) return false;
                        object val = k.GetValue(it.Name);
                        if (val == null) return false;
                        RegistryValueKind kind = RegistryValueKind.ExpandString;
                        try { kind = k.GetValueKind(it.Name); } catch { }
                        k.SetValue(newName, val, kind);
                        try { k.DeleteValue(it.Name, false); } catch { }
                    }
                }
                else return false;
                string newKey = it.Type == "system" ? "system::" + newName :
                    (it.Type == "local" ? "local::" + newName : "import::" + it.PackFolder + "::" + newName);
                RenameSchemeOriginalKey(oldKey, newKey, dataDir);
                return true;
            }
            catch { return false; }
        }

        public static bool OpenSchemeLocation(SchemeItem it, string dataDir)
        {
            try
            {
                if (it == null) return false;
                string filePath = "";
                string folder = "";
                if (it.Type == "import" && !string.IsNullOrEmpty(it.PackFolder))
                {
                    string packDir = Path.GetFullPath(Path.Combine(dataDir, "imported_packs", it.PackFolder));
                    if (Directory.Exists(packDir))
                    {
                        folder = packDir;
                        string packNorm = packDir.TrimEnd('\\') + "\\";
                        for (int i = 0; i < Roles.All.Length && filePath.Length == 0; i++)
                        {
                            string p = it.Cursors.ContainsKey(Roles.All[i].Name) ? it.Cursors[Roles.All[i].Name] : "";
                            if (!string.IsNullOrEmpty(p) && File.Exists(p) && Path.GetFullPath(p).StartsWith(packNorm, StringComparison.OrdinalIgnoreCase))
                                filePath = Path.GetFullPath(p);
                        }
                    }
                }
                else if (it.Type == "local")
                {
                    string localDir = Path.GetFullPath(Path.Combine(dataDir, "local_files", it.Name));
                    if (Directory.Exists(localDir))
                    {
                        folder = localDir;
                        string localNorm = localDir.TrimEnd('\\') + "\\";
                        for (int i = 0; i < Roles.All.Length && filePath.Length == 0; i++)
                        {
                            string p = it.Cursors.ContainsKey(Roles.All[i].Name) ? it.Cursors[Roles.All[i].Name] : "";
                            if (!string.IsNullOrEmpty(p) && File.Exists(p) && Path.GetFullPath(p).StartsWith(localNorm, StringComparison.OrdinalIgnoreCase))
                                filePath = Path.GetFullPath(p);
                        }
                    }
                    else
                    {
                        string lf = Path.Combine(dataDir, "local_schemes.json");
                        if (File.Exists(lf)) { filePath = Path.GetFullPath(lf); folder = Path.GetDirectoryName(filePath); }
                        else if (Directory.Exists(Path.Combine(dataDir, "local_files"))) folder = Path.Combine(dataDir, "local_files");
                    }
                }
                else
                {
                    for (int i = 0; i < Roles.All.Length; i++)
                    {
                        string rn = Roles.All[i].Name;
                        string raw = it.RawCursors.ContainsKey(rn) ? it.RawCursors[rn] : "";
                        string p = it.Cursors.ContainsKey(rn) ? it.Cursors[rn] : "";
                        if (!string.IsNullOrEmpty(p) && File.Exists(p))
                        {
                            if (!IsStandardAeroRaw(raw)) { filePath = Path.GetFullPath(p); break; }
                            if (filePath.Length == 0) filePath = Path.GetFullPath(p);
                        }
                    }
                    if (filePath.Length > 0) folder = Path.GetDirectoryName(filePath);
                    else
                    {
                        string cd = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Cursors");
                        if (Directory.Exists(cd)) folder = cd;
                    }
                }
                if (filePath.Length > 0 && File.Exists(filePath))
                {
                    System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + filePath + "\"");
                    return true;
                }
                if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                {
                    System.Diagnostics.Process.Start("explorer.exe", "\"" + folder + "\"");
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static string BuildInfText(Dictionary<string, object> manifestCursors, List<string> copyNames,
            Dictionary<string, string> exprByRole, string schemeNameClean)
        {
            List<string> infEntries = new List<string>();
            List<string> stringsLines = new List<string>();
            List<string> curSection = new List<string>();
            List<string> wregLines = new List<string>();
            for (int i = 0; i < Roles.All.Length; i++)
            {
                string rn = Roles.All[i].Name;
                string expr = exprByRole.ContainsKey(rn) ? exprByRole[rn] : "";
                infEntries.Add(expr);
                if (expr.Length > 0)
                    wregLines.Add("HKCU,\"Control Panel\\Cursors\"," + rn + ",0x00020000,\"" + expr + "\"");
                else
                    wregLines.Add("HKCU,\"Control Panel\\Cursors\"," + rn + ",0x00020000,\"\"");
            }
            for (int i = 0; i < Roles.All.Length; i++)
            {
                string rn = Roles.All[i].Name;
                string zname = "";
                if (!exprByRole.ContainsKey(rn)) continue;
                if (exprByRole[rn].IndexOf("%CUR_DIR%") >= 0)
                {
                    for (int q = 0; q < copyNames.Count; q++)
                    {
                        string zn = copyNames[q];
                        if (zn.IndexOf("_" + rn + ".", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            zname = zn; break;
                        }
                    }
                    if (zname.Length > 0)
                    {
                        string var = "c" + i.ToString("00");
                        stringsLines.Add(var + " = \"" + zname + "\"");
                        curSection.Add("\"" + zname + "\"");
                    }
                }
            }
            List<string> infLines = new List<string>();
            infLines.Add("[Version]"); infLines.Add("signature=\"$CHICAGO$\""); infLines.Add("");
            infLines.Add("[DefaultInstall]");
            if (copyNames.Count > 0) infLines.Add("CopyFiles = Scheme.Cur");
            infLines.Add("AddReg    = Scheme.Reg,Wreg");
            infLines.Add("");
            if (copyNames.Count > 0)
            {
                infLines.Add("[DestinationDirs]"); infLines.Add("Scheme.Cur = 10,\"%CUR_DIR%\""); infLines.Add("");
            }
            infLines.Add("[Scheme.Reg]");
            infLines.Add("HKCU,\"Control Panel\\Cursors\\Schemes\",\"%SCHEME_NAME%\",,\"" + string.Join(",", infEntries.ToArray()) + "\"");
            infLines.Add("");
            infLines.Add("[Wreg]");
            infLines.Add("HKCU,\"Control Panel\\Cursors\",,0x00020000,\"%SCHEME_NAME%\"");
            infLines.AddRange(wregLines);
            infLines.Add("");
            if (curSection.Count > 0)
            {
                infLines.Add("[Scheme.Cur]"); infLines.AddRange(curSection); infLines.Add("");
            }
            infLines.Add("[Strings]");
            infLines.Add("CUR_DIR = \"Cursors\\CursorRotator\"");
            infLines.Add("SCHEME_NAME = \"" + schemeNameClean + "\"");
            infLines.AddRange(stringsLines);
            infLines.Add("");
            return string.Join("\r\n", infLines.ToArray());
        }

        public static bool ExportSinglePack(SchemeItem it, string zipPath, int intervalVal, int intervalUnit, bool wasRunning)
        {
            if (it == null) return false;
            try
            {
                Dictionary<string, string> defaults = MakeDefaultCursors();
                Dictionary<string, object> manifestCursors = new Dictionary<string, object>();
                Dictionary<string, string> exprByRole = new Dictionary<string, string>();
                Dictionary<string, string> znameByRole = new Dictionary<string, string>();
                List<string> copyNames = new List<string>();
                List<KeyValuePair<string, string>> copyPairs = new List<KeyValuePair<string, string>>();
                for (int idx = 0; idx < Roles.All.Length; idx++)
                {
                    string rn = Roles.All[idx].Name;
                    string raw = it.RawCursors.ContainsKey(rn) ? (it.RawCursors[rn] ?? "").Trim() : "";
                    string p = it.Cursors.ContainsKey(rn) ? it.Cursors[rn] : "";
                    bool exists = !string.IsNullOrEmpty(p) && File.Exists(p);
                    string expr = "";
                    if (raw.Length > 0 && IsStandardAeroRaw(raw) && exists)
                    {
                        string baseName = Path.GetFileName(Environment.ExpandEnvironmentVariables(p));
                        manifestCursors[rn] = "%SystemRoot%\\Cursors\\" + baseName;
                        expr = "%10%\\Cursors\\" + baseName;
                    }
                    else if (exists)
                    {
                        string src = Path.GetFullPath(p);
                        string ext = Path.GetExtension(src).ToLowerInvariant();
                        if (string.IsNullOrEmpty(ext)) ext = ".cur";
                        string zname = "cursor_" + (idx + 1).ToString("00") + "_" + rn + ext;
                        copyPairs.Add(new KeyValuePair<string, string>(src, zname));
                        copyNames.Add(zname);
                        manifestCursors[rn] = zname;
                        znameByRole[rn] = zname;
                        expr = "%10%\\%CUR_DIR%\\%c" + idx.ToString("00") + "%";
                    }
                    else
                    {
                        string d = defaults.ContainsKey(rn) ? defaults[rn] : "";
                        string dres = ResolveRaw(d, "system", null);
                        if (!string.IsNullOrEmpty(dres) && File.Exists(dres))
                        {
                            string baseName = Path.GetFileName(Environment.ExpandEnvironmentVariables(dres));
                            manifestCursors[rn] = "%SystemRoot%\\Cursors\\" + baseName;
                            expr = "%10%\\Cursors\\" + baseName;
                        }
                        else
                        {
                            manifestCursors[rn] = "";
                            expr = "";
                        }
                    }
                    exprByRole[rn] = expr;
                }
                string schemeNameClean = (it.Name ?? "").Replace("\"", "").Trim();
                if (schemeNameClean.Length == 0) schemeNameClean = "CursorScheme";
                string infText = BuildInfText(manifestCursors, copyNames, exprByRole, schemeNameClean);
                Dictionary<string, object> settings = new Dictionary<string, object>();
                settings["interval_value"] = intervalVal;
                settings["interval_unit"] = intervalUnit;
                settings["was_running"] = wasRunning;
                Dictionary<string, object> scheme = new Dictionary<string, object>();
                scheme["name"] = it.Name;
                scheme["cursors"] = manifestCursors;
                Dictionary<string, object> manifest = new Dictionary<string, object>();
                manifest["app"] = "CursorRotatorPack";
                manifest["version"] = 2;
                manifest["exported_at"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss");
                manifest["settings"] = settings;
                manifest["schemes"] = new object[] { scheme };
                if (File.Exists(zipPath)) File.Delete(zipPath);
                using (FileStream fs = new FileStream(zipPath, FileMode.Create))
                using (ZipArchive za = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    ZipArchiveEntry ie = za.CreateEntry("AutoSetup.inf");
                    using (Stream es = ie.Open())
                    {
                        UnicodeEncoding ue = new UnicodeEncoding(false, true);
                        byte[] pre = ue.GetPreamble();
                        es.Write(pre, 0, pre.Length);
                        byte[] data = ue.GetBytes(infText);
                        es.Write(data, 0, data.Length);
                    }
                    ZipArchiveEntry me = za.CreateEntry("manifest.json");
                    using (Stream ms = me.Open())
                    {
                        byte[] data = Encoding.UTF8.GetBytes(JsonUtil.Serialize(manifest));
                        ms.Write(data, 0, data.Length);
                    }
                    for (int i = 0; i < copyPairs.Count; i++)
                    {
                        ZipArchiveEntry ce = za.CreateEntry(copyPairs[i].Value);
                        using (Stream es = ce.Open())
                        using (FileStream sf = File.OpenRead(copyPairs[i].Key))
                            sf.CopyTo(es);
                    }
                }
                return true;
            }
            catch { return false; }
        }

        public static bool ExportSelectedPack(List<SchemeItem> list, string zipPath, int intervalVal, int intervalUnit, bool wasRunning)
        {
            try
            {
                Dictionary<string, string> zipMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                List<string> ordered = new List<string>();
                List<object> schemes = new List<object>();
                for (int k = 0; k < list.Count; k++)
                {
                    SchemeItem it = list[k];
                    Dictionary<string, object> cursors = new Dictionary<string, object>();
                    for (int r = 0; r < Roles.All.Length; r++)
                    {
                        string rn = Roles.All[r].Name;
                        string raw = it.RawCursors.ContainsKey(rn) ? (it.RawCursors[rn] ?? "").Trim() : "";
                        if (raw.Length == 0) { cursors[rn] = ""; continue; }
                        if (IsStandardAeroRaw(raw))
                        {
                            string p = it.Cursors.ContainsKey(rn) ? it.Cursors[rn] : "";
                            cursors[rn] = "%SystemRoot%\\Cursors\\" + Path.GetFileName(Environment.ExpandEnvironmentVariables(p));
                            continue;
                        }
                        string res = it.Cursors.ContainsKey(rn) ? it.Cursors[rn] : "";
                        if (string.IsNullOrEmpty(res) || !File.Exists(res)) { cursors[rn] = raw; continue; }
                        string ap = Path.GetFullPath(res);
                        string rel;
                        if (!zipMap.TryGetValue(ap, out rel))
                        {
                            string hash;
                            using (System.Security.Cryptography.SHA1 sha = System.Security.Cryptography.SHA1.Create())
                            {
                                byte[] hb = sha.ComputeHash(Encoding.UTF8.GetBytes(ap));
                                StringBuilder sb = new StringBuilder();
                                for (int i = 0; i < 4 && i < hb.Length; i++) sb.Append(hb[i].ToString("x2"));
                                hash = sb.ToString();
                            }
                            rel = "files/" + hash + "_" + SanitizeName(Path.GetFileName(ap));
                            zipMap[ap] = rel;
                            ordered.Add(ap);
                        }
                        cursors[rn] = rel;
                    }
                    Dictionary<string, object> sc = new Dictionary<string, object>();
                    sc["name"] = it.Name;
                    sc["cursors"] = cursors;
                    schemes.Add(sc);
                }
                Dictionary<string, object> settings = new Dictionary<string, object>();
                settings["interval_value"] = intervalVal;
                settings["interval_unit"] = intervalUnit;
                settings["was_running"] = wasRunning;
                Dictionary<string, object> manifest = new Dictionary<string, object>();
                manifest["app"] = "CursorRotatorPack";
                manifest["version"] = 2;
                manifest["exported_at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                manifest["settings"] = settings;
                manifest["schemes"] = schemes.ToArray();
                if (File.Exists(zipPath)) File.Delete(zipPath);
                using (FileStream fs = new FileStream(zipPath, FileMode.Create))
                using (ZipArchive za = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    ZipArchiveEntry me = za.CreateEntry("manifest.json");
                    using (Stream ms = me.Open())
                    {
                        byte[] data = Encoding.UTF8.GetBytes(JsonUtil.Serialize(manifest));
                        ms.Write(data, 0, data.Length);
                    }
                    for (int i = 0; i < ordered.Count; i++)
                    {
                        string ap = ordered[i];
                        ZipArchiveEntry ce = za.CreateEntry(zipMap[ap]);
                        using (Stream es = ce.Open())
                        using (FileStream sf = File.OpenRead(ap))
                            sf.CopyTo(es);
                    }
                }
                return true;
            }
            catch { return false; }
        }

        public static bool ExportPack(SchemeItem it, string zipPath)
        {
            try
            {
                if (File.Exists(zipPath)) File.Delete(zipPath);
                using (FileStream fs = new FileStream(zipPath, FileMode.Create))
                using (ZipArchive za = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    Dictionary<string, object> cursors = new Dictionary<string, object>();
                    HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < Roles.All.Length; i++)
                    {
                        string rn = Roles.All[i].Name;
                        string src = it.Cursors.ContainsKey(rn) ? it.Cursors[rn] : "";
                        if (!string.IsNullOrEmpty(src) && File.Exists(src))
                        {
                            string bn = Path.GetFileName(src);
                            if (used.Contains(bn)) bn = Guid.NewGuid().ToString("N").Substring(0, 6) + "_" + bn;
                            used.Add(bn);
                            ZipArchiveEntry e = za.CreateEntry("files/" + bn);
                            using (Stream es = e.Open())
                            using (FileStream sf = File.OpenRead(src))
                            {
                                sf.CopyTo(es);
                            }
                            cursors[rn] = "files\\" + bn;
                        }
                        else cursors[rn] = "";
                    }
                    Dictionary<string, object> scheme = new Dictionary<string, object>();
                    scheme["name"] = it.Name;
                    scheme["cursors"] = cursors;
                    Dictionary<string, object> manifest = new Dictionary<string, object>();
                    manifest["app"] = "CursorRotatorPack";
                    manifest["name"] = it.Name;
                    manifest["schemes"] = new object[] { scheme };
                    manifest["settings"] = new Dictionary<string, object>();
                    ZipArchiveEntry me = za.CreateEntry("manifest.json");
                    using (Stream ms = me.Open())
                    {
                        byte[] data = Encoding.UTF8.GetBytes(JsonUtil.Serialize(manifest));
                        ms.Write(data, 0, data.Length);
                    }
                }
                return true;
            }
            catch { return false; }
        }
    }
}