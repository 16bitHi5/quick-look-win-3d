using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QuickLook.Common.Plugin;

namespace QuickLook.Plugin.Model3DViewer
{
    // Uses Windows' registered thumbnail provider (typically Blender's) and never opens the scene.
    internal static class BlendPreview
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeSize { public int Width; public int Height; }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            void GetImage(NativeSize size, uint flags, out IntPtr bitmap);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(string path, IntPtr bindContext,
            [MarshalAs(UnmanagedType.LPStruct)] Guid iid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr handle);

        public static void Show(string path, ContextObject context)
        {
            context.Title = Path.GetFileName(path);
            var panel = new Grid();
            context.ViewerContent = panel;
            try
            {
                var embedded = ReadEmbeddedPreview(path);
                if (embedded != null)
                {
                    panel.Children.Add(new Image { Source = embedded, Stretch = Stretch.Uniform, Margin = new Thickness(12) });
                    context.IsBusy = false;
                    return;
                }
                SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out var item);
                IntPtr handle = IntPtr.Zero;
                try
                {
                    // THUMBNAILONLY: never mistake the Blender application icon for a scene preview.
                    item.GetImage(new NativeSize { Width = 1024, Height = 1024 }, 0x8, out handle);
                    var image = Imaging.CreateBitmapSourceFromHBitmap(handle, IntPtr.Zero, Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    image.Freeze();
                    panel.Children.Add(new Image { Source = image, Stretch = Stretch.Uniform, Margin = new Thickness(12) });
                }
                finally
                {
                    if (handle != IntPtr.Zero) DeleteObject(handle);
                    Marshal.ReleaseComObject(item);
                }
            }
            catch
            {
                panel.Children.Add(new TextBlock {
                    Text = "No saved Blender preview is available in this file. Save the scene with a preview in Blender and try again.",
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(30),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                });
            }
            context.IsBusy = false;
        }

        private static BitmapSource ReadEmbeddedPreview(string path)
        {
            using (var file = File.OpenRead(path))
            {
                var signature = new byte[4];
                if (file.Read(signature, 0, 4) != 4) return null;
                file.Position = 0;
                Stream stream = file;
                if (signature[0] == 0x1f && signature[1] == 0x8b)
                    stream = new GZipStream(file, CompressionMode.Decompress);
                else if (signature[0] == 0x28 && signature[1] == 0xb5 && signature[2] == 0x2f && signature[3] == 0xfd)
                    stream = new ZstdSharp.DecompressionStream(file);
                using (stream)
                using (var reader = new BinaryReader(stream))
                {
                    var header = reader.ReadBytes(12);
                    if (header.Length != 12 || Encoding.ASCII.GetString(header, 0, 7) != "BLENDER") return null;
                    bool modern = header[7] == '1' && header[8] == '7';
                    if (modern)
                    {
                        var rest = reader.ReadBytes(5);
                        if (rest.Length != 5 || header[9] != '-' || header[10] != '0' || header[11] != '1' || rest[0] != 'v') return null;
                    }
                    else if ((header[7] != '-' && header[7] != '_') || header[8] != 'v') return null;
                    int blockHeader = modern ? 32 : (header[7] == '-' ? 24 : 20);
                    for (int blocks = 0; blocks < 1024; blocks++)
                    {
                        var block = reader.ReadBytes(blockHeader);
                        if (block.Length != blockHeader) return null;
                        long blockLength = modern ? BitConverter.ToInt64(block, 16) : BitConverter.ToInt32(block, 4);
                        if (blockLength < 0 || blockLength > 64 * 1024 * 1024) return null;
                        int length = (int)blockLength;
                        string code = Encoding.ASCII.GetString(block, 0, 4);
                        if (code == "REND")
                        {
                            var skip = reader.ReadBytes(length);
                            if (skip.Length != length) return null;
                            continue;
                        }
                        if (code != "TEST" || length < 8) return null;
                        int width = reader.ReadInt32(), height = reader.ReadInt32();
                        if (width < 1 || height < 1 || width > 4096 || height > 4096 || (long)width * height * 4 != length - 8) return null;
                        var pixels = reader.ReadBytes(length - 8);
                        if (pixels.Length != length - 8) return null;
                        int stride = width * 4;
                        var flipped = new byte[pixels.Length];
                        for (int y = 0; y < height; y++) Buffer.BlockCopy(pixels, (height - 1 - y) * stride, flipped, y * stride, stride);
                        for (int i = 0; i < flipped.Length; i += 4) { byte red = flipped[i]; flipped[i] = flipped[i + 2]; flipped[i + 2] = red; }
                        var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, flipped, stride);
                        image.Freeze();
                        return image;
                    }
                    return null;
                }
            }
        }
    }
}
