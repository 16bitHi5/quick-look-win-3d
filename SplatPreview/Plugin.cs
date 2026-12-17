using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using QuickLook.Common.Plugin;

namespace QuickLook.Plugin.SplatPreview
{
    public sealed class Plugin : IViewer
    {
        private SplatPanel panel;
        public int Priority => 10;
        public void Init() { }
        public bool CanHandle(string path)
        {
            if (Directory.Exists(path)) return false;
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".psht" || ext == ".splat" || ext == ".spz" || ext == ".ksplat") return true;
            return ext == ".ply" && IsSplatPly(path);
        }

        private static bool IsSplatPly(string path)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var bytes = new byte[16384]; int read = stream.Read(bytes, 0, bytes.Length);
                    string header = Encoding.ASCII.GetString(bytes, 0, read);
                    int end = header.IndexOf("end_header", StringComparison.Ordinal);
                    if (end < 0) return false;
                    header = header.Substring(0, end);
                    return header.StartsWith("ply") && header.Contains("property float f_dc_0") && header.Contains("property float scale_0") && header.Contains("property float opacity");
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        public void Prepare(string path, ContextObject context) => context.SetPreferredSizeFit(new Size(1200, 900), 0.8);
        public void View(string path, ContextObject context)
        {
            var ext = Path.GetExtension(path);
            bool postshot = ext.Equals(".psht", StringComparison.OrdinalIgnoreCase);
            string model = postshot ? Path.ChangeExtension(path, ".ply") : path;
            context.Title = Path.GetFileName(path);
            if (postshot && (!File.Exists(model) || !IsSplatPly(model)))
            {
                context.ViewerContent = new TextBlock { Text = "Postshot project: no matching Gaussian-splat PLY was found alongside this file. Export a PLY from Postshot with the same name to preview it here.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(32), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                context.IsBusy = false;
                return;
            }
            panel = new SplatPanel();
            panel.LoadedModel += () => context.IsBusy = false;
            context.ViewerContent = panel;
            panel.Load(model, postshot);
        }
        public void Cleanup() { panel?.Dispose(); panel = null; }
    }
}
