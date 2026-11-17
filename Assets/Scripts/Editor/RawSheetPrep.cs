#if UNITY_EDITOR
using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Turns the team's raw grid sheets (e.g. 9x9 cells of 2000 px = 18000 px, larger than any texture
    /// Unity can load) into cropped, downscaled sheets the sheet builders can slice.
    /// The PNG is decoded row by row (8-bit RGB/RGBA, not interlaced), so memory stays small whatever
    /// the picture size. Cell grids are read left to right, top to bottom; rects are in cell pixels
    /// with y measured from the top of the cell.
    /// </summary>
    public static class RawSheetPrep
    {
        /// <summary>Concatenated IDAT payloads of a PNG as one stream (the zlib data).</summary>
        sealed class IdatStream : Stream
        {
            readonly Stream s; int left; bool end;
            public IdatStream(Stream s, int first) { this.s = s; left = first; }
            public override int Read(byte[] buf, int off, int count)
            {
                while (left == 0)
                {
                    if (end) return 0;
                    s.Position += 4; // CRC of the previous chunk
                    int len = ReadBE(s); string type = ReadType(s);
                    if (type != "IDAT") { end = true; return 0; }
                    left = len;
                }
                int n = s.Read(buf, off, Math.Min(count, left));
                left -= n;
                return n;
            }
            public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override long Seek(long o, SeekOrigin so) => throw new NotSupportedException();
            public override void SetLength(long v) => throw new NotSupportedException();
            public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
        }

        static int ReadBE(Stream s) { int v = 0; for (int i = 0; i < 4; i++) v = v << 8 | s.ReadByte(); return v; }
        static string ReadType(Stream s) { var b = new byte[4]; s.Read(b, 0, 4); return System.Text.Encoding.ASCII.GetString(b); }

        public static Vector2Int Size(string path)
        {
            using var fs = File.OpenRead(path);
            fs.Position = 16;
            return new Vector2Int(ReadBE(fs), ReadBE(fs));
        }

        /// <summary>Calls <paramref name="onRow"/>(y from the top, RGBA bytes) for every row of the picture.</summary>
        public static Vector2Int ReadRows(string path, Action<int, byte[]> onRow)
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
            fs.Position = 8;
            int w = 0, h = 0, ch = 0;
            while (true)
            {
                int len = ReadBE(fs); string type = ReadType(fs);
                if (type == "IHDR")
                {
                    w = ReadBE(fs); h = ReadBE(fs);
                    int depth = fs.ReadByte(), color = fs.ReadByte(); fs.ReadByte(); fs.ReadByte(); int interlace = fs.ReadByte();
                    if (depth != 8 || interlace != 0 || (color != 6 && color != 2))
                        throw new Exception($"{path}: only 8-bit RGB/RGBA non-interlaced PNGs (depth {depth}, colour {color}, interlace {interlace})");
                    ch = color == 6 ? 4 : 3;
                    fs.Position += 4;
                }
                else if (type == "IDAT")
                {
                    var idat = new IdatStream(fs, len);
                    idat.ReadByte(); idat.ReadByte(); // zlib header
                    using var z = new DeflateStream(idat, CompressionMode.Decompress);
                    int stride = w * ch;
                    var cur = new byte[stride]; var prev = new byte[stride]; var rgba = new byte[w * 4];
                    for (int y = 0; y < h; y++)
                    {
                        int filter = z.ReadByte();
                        for (int got = 0; got < stride;)
                        {
                            int n = z.Read(cur, got, stride - got);
                            if (n <= 0) throw new Exception($"{path}: data ends at row {y}");
                            got += n;
                        }
                        Unfilter(filter, cur, prev, ch);
                        if (ch == 4) Buffer.BlockCopy(cur, 0, rgba, 0, stride);
                        else for (int x = 0; x < w; x++) { rgba[x * 4] = cur[x * 3]; rgba[x * 4 + 1] = cur[x * 3 + 1]; rgba[x * 4 + 2] = cur[x * 3 + 2]; rgba[x * 4 + 3] = 255; }
                        onRow(y, rgba);
                        (cur, prev) = (prev, cur);
                    }
                    return new Vector2Int(w, h);
                }
                else fs.Position += len + 4;
            }
        }

        static void Unfilter(int f, byte[] c, byte[] p, int bpp)
        {
            int n = c.Length;
            switch (f)
            {
                case 0: break;
                case 1: for (int i = bpp; i < n; i++) c[i] += c[i - bpp]; break;
                case 2: for (int i = 0; i < n; i++) c[i] += p[i]; break;
                case 3:
                    for (int i = 0; i < n; i++) c[i] += (byte)(((i >= bpp ? c[i - bpp] : 0) + p[i]) >> 1);
                    break;
                case 4:
                    for (int i = 0; i < n; i++)
                    {
                        int a = i >= bpp ? c[i - bpp] : 0, b = p[i], cc = i >= bpp ? p[i - bpp] : 0;
                        int pa = Math.Abs(b - cc), pb = Math.Abs(a - cc), pc = Math.Abs(a + b - 2 * cc);
                        c[i] += (byte)(pa <= pb && pa <= pc ? a : pb <= pc ? b : cc);
                    }
                    break;
                default: throw new Exception("bad PNG filter " + f);
            }
        }

        /// <summary>Opaque bounds of every frame (alpha above <paramref name="threshold"/>), in cell pixels, y from the top. Empty frames give width 0.</summary>
        public static RectInt[] MeasureCells(string path, int cellW, int cellH, int frames, int threshold = 16)
        {
            var size = Size(path);
            int cols = size.x / cellW;
            var x0 = new int[frames]; var x1 = new int[frames]; var y0 = new int[frames]; var y1 = new int[frames];
            for (int i = 0; i < frames; i++) { x0[i] = y0[i] = int.MaxValue; x1[i] = y1[i] = -1; }
            ReadRows(path, (y, row) =>
            {
                int r = y / cellH, ly = y % cellH;
                for (int c = 0; c < cols; c++)
                {
                    int f = r * cols + c;
                    if (f >= frames) return;
                    int bx = c * cellW;
                    for (int x = 0; x < cellW; x++)
                        if (row[(bx + x) * 4 + 3] > threshold)
                        {
                            if (x < x0[f]) x0[f] = x;
                            if (x > x1[f]) x1[f] = x;
                            if (ly < y0[f]) y0[f] = ly;
                            if (ly > y1[f]) y1[f] = ly;
                        }
                }
            });
            var res = new RectInt[frames];
            for (int i = 0; i < frames; i++)
                res[i] = x1[i] < 0 ? new RectInt(0, 0, 0, 0) : new RectInt(x0[i], y0[i], x1[i] - x0[i] + 1, y1[i] - y0[i] + 1);
            return res;
        }

        public static RectInt Union(RectInt[] rects, int from = 0, int to = int.MaxValue)
        {
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
            for (int i = from; i < Math.Min(to, rects.Length); i++)
            {
                var r = rects[i];
                if (r.width == 0) continue;
                x0 = Math.Min(x0, r.xMin); y0 = Math.Min(y0, r.yMin); x1 = Math.Max(x1, r.xMax); y1 = Math.Max(y1, r.yMax);
            }
            return x1 < x0 ? new RectInt(0, 0, 0, 0) : new RectInt(x0, y0, x1 - x0, y1 - y0);
        }

        /// <summary>
        /// Writes <paramref name="dst"/>: the frames listed in <paramref name="frameList"/> (all when null), each cut to
        /// <paramref name="crop"/> (cell pixels, y from the top), area-averaged down by <paramref name="scale"/> and laid out
        /// <paramref name="outCols"/> per row. Returns the output cell size.
        /// </summary>
        public static Vector2Int Export(string src, int cellW, int cellH, int frames, RectInt crop, float scale, int outCols, string dst, int[] frameList = null)
        {
            var size = Size(src);
            int cols = size.x / cellW;
            int ow = Mathf.Max(1, Mathf.RoundToInt(crop.width * scale)), oh = Mathf.Max(1, Mathf.RoundToInt(crop.height * scale));
            if (frameList == null) { frameList = new int[frames]; for (int i = 0; i < frames; i++) frameList[i] = i; }
            int outN = frameList.Length, outRows = (outN + outCols - 1) / outCols;
            int texW = outCols * ow, texH = outRows * oh;
            if (texW > 16384 || texH > 16384) throw new Exception($"{dst}: {texW}x{texH} is too large; use more columns or a smaller scale");
            var pixels = new Color32[texW * texH];
            // source frame -> output slots (a frame may be listed more than once)
            var slots = new System.Collections.Generic.List<int>[frames];
            for (int o = 0; o < outN; o++) (slots[frameList[o]] ??= new System.Collections.Generic.List<int>()).Add(o);
            var xmap = new int[crop.width];
            for (int x = 0; x < crop.width; x++) xmap[x] = Math.Min(ow - 1, (int)(x * (long)ow / crop.width));
            int[][] acc = new int[cols][]; // per cell of the current row: ow*oh*5 (r*a, g*a, b*a, a, n)
            int curRow = -1;

            void Flush()
            {
                if (curRow < 0) return;
                for (int c = 0; c < cols; c++)
                {
                    int f = curRow * cols + c;
                    if (f >= frames || acc[c] == null) continue;
                    var a = acc[c];
                    if (slots[f] != null)
                        foreach (int o in slots[f])
                        {
                            int ox0 = o % outCols * ow, oyTop = o / outCols * oh;
                            for (int oy = 0; oy < oh; oy++)
                            {
                                int ty = texH - 1 - (oyTop + oy);
                                for (int ox = 0; ox < ow; ox++)
                                {
                                    int k = (oy * ow + ox) * 5;
                                    int n = a[k + 4]; if (n == 0) continue;
                                    int sa = a[k + 3];
                                    var col = sa == 0 ? new Color32(0, 0, 0, 0) : new Color32((byte)(a[k] / sa), (byte)(a[k + 1] / sa), (byte)(a[k + 2] / sa), (byte)(sa / n));
                                    pixels[ty * texW + ox0 + ox] = col;
                                }
                            }
                        }
                    Array.Clear(a, 0, a.Length);
                }
            }

            ReadRows(src, (y, row) =>
            {
                int r = y / cellH, ly = y % cellH;
                if (r != curRow) { Flush(); curRow = r; }
                if (ly < crop.yMin || ly >= crop.yMax) return;
                int oy = Math.Min(oh - 1, (int)((ly - crop.yMin) * (long)oh / crop.height));
                for (int c = 0; c < cols; c++)
                {
                    int f = r * cols + c;
                    if (f >= frames) break;
                    if (slots[f] == null) continue;
                    var a = acc[c] ??= new int[ow * oh * 5];
                    int bx = (c * cellW + crop.xMin) * 4, rowK = oy * ow;
                    for (int x = 0; x < crop.width; x++)
                    {
                        int p = bx + x * 4;
                        int al = row[p + 3];
                        int k = (rowK + xmap[x]) * 5;
                        a[k] += row[p] * al; a[k + 1] += row[p + 1] * al; a[k + 2] += row[p + 2] * al; a[k + 3] += al; a[k + 4]++;
                    }
                }
            });
            Flush();
            var tex = new Texture2D(texW, texH, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            File.WriteAllBytes(dst, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return new Vector2Int(ow, oh);
        }
    }
}
#endif
