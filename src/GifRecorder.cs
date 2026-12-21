using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace TeachTool
{
    internal sealed class GifRecorder : IDisposable
    {
        private readonly Rectangle _region;
        private readonly int _fps;
        private readonly List<Bitmap> _frames = new List<Bitmap>();
        private readonly object _lock = new object();
        private Thread _captureThread;
        private volatile bool _recording;

        public int FrameCount
        {
            get { lock (_lock) { return _frames.Count; } }
        }

        public bool IsRecording
        {
            get { return _recording; }
        }

        public GifRecorder(Rectangle region, int fps = 10)
        {
            _region = region;
            _fps = Math.Max(1, Math.Min(30, fps));
        }

        public void Start()
        {
            if (_recording) return;
            _recording = true;
            _captureThread = new Thread(CaptureLoop)
            {
                IsBackground = true,
                Name = "GifCaptureThread"
            };
            _captureThread.Start();
        }

        public void StopCapture()
        {
            _recording = false;
            if (_captureThread != null && _captureThread.IsAlive)
            {
                _captureThread.Join(3000);
            }
        }

        public void Save(string outputPath)
        {
            StopCapture();

            List<Bitmap> framesCopy;
            lock (_lock)
            {
                framesCopy = new List<Bitmap>(_frames);
                _frames.Clear();
            }

            if (framesCopy.Count == 0)
                throw new InvalidOperationException("No frames were captured.");

            try
            {
                SaveFramesAsAnimatedGif(framesCopy, outputPath, _fps);
            }
            finally
            {
                foreach (var bmp in framesCopy)
                {
                    bmp.Dispose();
                }
            }
        }

        private void CaptureLoop()
        {
            int intervalMs = 1000 / _fps;
            var sw = new Stopwatch();

            while (_recording)
            {
                sw.Restart();
                try
                {
                    var bmp = new Bitmap(_region.Width, _region.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.CopyFromScreen(_region.Location, System.Drawing.Point.Empty, _region.Size);
                    }

                    lock (_lock)
                    {
                        _frames.Add(bmp);
                    }
                }
                catch
                {
                    // Ignore transient screen lock / UAC frame capture errors
                }

                int elapsed = (int)sw.ElapsedMilliseconds;
                int sleep = intervalMs - elapsed;
                if (sleep > 0 && _recording)
                {
                    Thread.Sleep(sleep);
                }
            }
        }

        private static void SaveFramesAsAnimatedGif(List<Bitmap> frames, string outputPath, int fps)
        {
            var encoder = new GifBitmapEncoder();
            foreach (var bmp in frames)
            {
                IntPtr hBitmap = bmp.GetHbitmap();
                try
                {
                    BitmapSource source = Imaging.CreateBitmapSourceFromHBitmap(
                        hBitmap,
                        IntPtr.Zero,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    source.Freeze();
                    encoder.Frames.Add(BitmapFrame.Create(source));
                }
                finally
                {
                    NativeMethods.DeleteObject(hBitmap);
                }
            }

            byte[] rawGif;
            using (var ms = new MemoryStream())
            {
                encoder.Save(ms);
                rawGif = ms.ToArray();
            }

            ushort delayCs = (ushort)Math.Max(2, (int)Math.Round(100.0 / fps));
            byte[] patchedGif = PatchGifLoopAndDelay(rawGif, delayCs);
            File.WriteAllBytes(outputPath, patchedGif);
        }

        /// <summary>
        /// Injects NETSCAPE2.0 infinite loop extension and sets exact frame delays in GIF89a.
        /// </summary>
        private static byte[] PatchGifLoopAndDelay(byte[] gif, ushort delayCs)
        {
            if (gif.Length < 13) return gif;

            byte delayLo = (byte)(delayCs & 0xFF);
            byte delayHi = (byte)((delayCs >> 8) & 0xFF);

            using (var outMs = new MemoryStream(gif.Length + 64))
            {
                // Header (6 bytes: GIF89a) + Logical Screen Descriptor (7 bytes)
                int pos = 13;
                byte packed = gif[10];
                if ((packed & 0x80) != 0)
                {
                    int gctSize = 3 * (1 << ((packed & 0x07) + 1));
                    pos += gctSize;
                }

                if (pos > gif.Length) return gif;

                // Write header + LSD + GCT
                outMs.Write(gif, 0, pos);

                // Write NETSCAPE2.0 application extension for infinite looping
                byte[] netscapeExt = new byte[]
                {
                    0x21, 0xFF, 0x0B,
                    (byte)'N', (byte)'E', (byte)'T', (byte)'S', (byte)'C', (byte)'A', (byte)'P', (byte)'E',
                    (byte)'2', (byte)'.', (byte)'0',
                    0x03, 0x01, 0x00, 0x00, 0x00
                };
                outMs.Write(netscapeExt, 0, netscapeExt.Length);

                bool hasPendingGce = false;

                while (pos < gif.Length)
                {
                    byte b = gif[pos];
                    if (b == 0x3B) // Trailer
                    {
                        outMs.WriteByte(0x3B);
                        break;
                    }
                    else if (b == 0x21) // Extension
                    {
                        if (pos + 1 >= gif.Length) break;
                        byte label = gif[pos + 1];
                        int start = pos;
                        pos += 2;

                        if (label == 0xF9 && pos + 5 < gif.Length && gif[pos] == 0x04)
                        {
                            // Graphic Control Extension: patch delay (bytes +2, +3 after block size)
                            outMs.WriteByte(0x21);
                            outMs.WriteByte(0xF9);
                            outMs.WriteByte(0x04);
                            outMs.WriteByte(gif[pos + 1]); // packed
                            outMs.WriteByte(delayLo);
                            outMs.WriteByte(delayHi);
                            outMs.WriteByte(gif[pos + 4]); // transparent color index
                            outMs.WriteByte(0x00); // terminator
                            pos += 6;
                            hasPendingGce = true;
                        }
                        else
                        {
                            // Copy other extension + sub-blocks verbatim
                            if (pos < gif.Length)
                            {
                                int blockSize = gif[pos];
                                pos += 1 + blockSize;
                                while (pos < gif.Length && gif[pos] != 0x00)
                                {
                                    pos += 1 + gif[pos];
                                }
                                if (pos < gif.Length) pos++; // skip 0x00 terminator
                            }
                            outMs.Write(gif, start, pos - start);
                        }
                    }
                    else if (b == 0x2C) // Image Descriptor
                    {
                        if (!hasPendingGce)
                        {
                            byte[] gce = new byte[] { 0x21, 0xF9, 0x04, 0x04, delayLo, delayHi, 0x00, 0x00 };
                            outMs.Write(gce, 0, gce.Length);
                        }
                        hasPendingGce = false;

                        int start = pos;
                        if (pos + 10 > gif.Length) break;
                        byte imgPacked = gif[pos + 9];
                        pos += 10;
                        if ((imgPacked & 0x80) != 0)
                        {
                            int lctSize = 3 * (1 << ((imgPacked & 0x07) + 1));
                            pos += lctSize;
                        }
                        if (pos < gif.Length)
                        {
                            pos++; // LZW minimum code size
                            while (pos < gif.Length && gif[pos] != 0x00)
                            {
                                pos += 1 + gif[pos];
                            }
                            if (pos < gif.Length) pos++; // 0x00 terminator
                        }
                        outMs.Write(gif, start, pos - start);
                    }
                    else
                    {
                        // Unexpected byte, copy remaining
                        outMs.Write(gif, pos, gif.Length - pos);
                        break;
                    }
                }

                return outMs.ToArray();
            }
        }

        public void Dispose()
        {
            _recording = false;
            lock (_lock)
            {
                foreach (var bmp in _frames)
                    bmp.Dispose();
                _frames.Clear();
            }
        }
    }
}
