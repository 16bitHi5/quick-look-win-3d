using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace QuickLook.Plugin.SplatPreview
{
    public sealed class SplatPanel : UserControl, IDisposable
    {
        private readonly WebView2 web = new WebView2();
        public event Action LoadedModel;
        public SplatPanel() { web.DefaultBackgroundColor = Color.FromArgb(28,28,30); Content = web; }
        public async void Load(string file, bool fromPostshot)
        {
            try
            {
                string root = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                var env = await CoreWebView2Environment.CreateAsync(userDataFolder: Path.Combine(Path.GetTempPath(), "QuickLook.SplatPreview"));
                await web.EnsureCoreWebView2Async(env);
                var core = web.CoreWebView2;
                core.SetVirtualHostNameToFolderMapping("splat-viewer.local", Path.Combine(root, "renderer"), CoreWebView2HostResourceAccessKind.Allow);
                core.SetVirtualHostNameToFolderMapping("splat-asset.local", Path.GetDirectoryName(file), CoreWebView2HostResourceAccessKind.Allow);
                core.WebMessageReceived += (sender, args) => LoadedModel?.Invoke();
                string url = "https://splat-asset.local/" + Uri.EscapeDataString(Path.GetFileName(file));
                web.Source = new Uri("https://splat-viewer.local/index.html?url=" + Uri.EscapeDataString(url) + (fromPostshot ? "&companion=1" : ""));
            }
            catch { LoadedModel?.Invoke(); }
        }
        public void Dispose() => web.Dispose();
    }
}
