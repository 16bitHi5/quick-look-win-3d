using System.IO;
using System.Linq;
using System.Windows;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using QuickLook.Common.Plugin;

namespace QuickLook.Plugin.Model3DViewer
{
    public class Plugin : IViewer
    {
        // 対応する3Dモデル拡張子(優先順: glb → vrm/vrma → fbx)
        private static readonly string[] SupportedExtensions =
            { ".glb", ".vrm", ".vrma", ".fbx", ".bvh", ".blend", ".obj", ".mtl", ".vox" };

        private ModelViewerPanel _panel;
        private CancellationTokenSource _conversion;
        private string _convertedFile;

        public int Priority => 0;

        public void Init()
        {
        }

        public bool CanHandle(string path)
        {
            if (Directory.Exists(path)) return false;
            return SupportedExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());
        }

        public void Prepare(string path, ContextObject context)
        {
            // タイトルバー系は上書きしない。既定(TitlebarOverlap=false,
            // TitlebarAutoHide=false)に任せることで、画像プレビューと同じ
            // 「常時表示の標準ヘッダー(ファイル名＋ツールバー)」になる。
            // 組み込みの3Dビューア HelixViewer も同様にタイトルバーを上書きしない。
            context.SetPreferredSizeFit(new Size(1200, 900), 0.8);
        }

        public async void View(string path, ContextObject context)
        {
            if (Path.GetExtension(path).Equals(".mtl", StringComparison.OrdinalIgnoreCase))
            {
                var obj = FindAssociatedObj(path);
                if (obj == null)
                {
                    context.Title = Path.GetFileName(path);
                    context.ViewerContent = new TextBlock { Text = "No matching OBJ file found next to this material file.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(30), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                    context.IsBusy = false;
                    return;
                }
                ShowModel(obj, context, path);
                context.Title = Path.GetFileName(path) + " — " + Path.GetFileName(obj);
                return;
            }
            if (Path.GetExtension(path).Equals(".blend", StringComparison.OrdinalIgnoreCase))
            {
                BlendPreview.Show(path, context);
                var still = context.ViewerContent as Grid;
                var status = new TextBlock {
                    Text = "Preparing interactive 3D preview...", Margin = new Thickness(12),
                    Padding = new Thickness(8), Background = Brushes.Black, Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom
                };
                still?.Children.Add(status);
                var cts = new CancellationTokenSource();
                _conversion = cts;
                try
                {
                    string output = await Task.Run(() => ConvertBlend(path, cts.Token));
                    if (cts.IsCancellationRequested) { TryDelete(output); return; }
                    _convertedFile = output;
                    ShowModel(output, context);
                    context.Title = Path.GetFileName(path);
                }
                catch (OperationCanceledException) { }
                catch (Exception error)
                {
                    System.Diagnostics.Debug.WriteLine(error);
                    if (!cts.IsCancellationRequested) status.Text = "Interactive preview unavailable; showing saved image.";
                }
                return;
            }
            ShowModel(path, context);
        }

        private static string FindAssociatedObj(string materialPath)
        {
            string directory = Path.GetDirectoryName(materialPath);
            string target = Path.GetFullPath(materialPath);
            var matches = new System.Collections.Generic.List<string>();
            foreach (var candidate in Directory.EnumerateFiles(directory, "*.obj"))
            {
                try
                {
                    foreach (var line in File.ReadLines(candidate).Take(4096))
                    {
                        var trimmed = line.Trim();
                        if (!trimmed.StartsWith("mtllib ", StringComparison.OrdinalIgnoreCase)) continue;
                        string reference = trimmed.Substring(7).Trim().Trim('"');
                        if (string.Equals(Path.GetFullPath(Path.Combine(directory, reference)), target, StringComparison.OrdinalIgnoreCase)) { matches.Add(candidate); break; }
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (ArgumentException) { }
            }
            string sameName = Path.ChangeExtension(materialPath, ".obj");
            if (matches.Any(m => string.Equals(m, sameName, StringComparison.OrdinalIgnoreCase))) return sameName;
            if (matches.Count == 1) return matches[0];
            if (matches.Count > 1) return null;
            return File.Exists(sameName) ? sameName : null;
        }

        private void ShowModel(string path, ContextObject context, string materialPath = null)
        {
            _panel = new ModelViewerPanel();
            // renderer が読み込み完了(成功/失敗)を通知したらスピナーを止める
            _panel.ModelLoaded += () => context.IsBusy = false;
            _panel.LoadModel(path, context.Theme, materialPath);

            context.ViewerContent = _panel;
            context.Title = Path.GetFileName(path);
        }

        public void Cleanup()
        {
            _conversion?.Cancel();
            _conversion = null;
            _panel?.Dispose();
            _panel = null;
            TryDelete(_convertedFile);
            _convertedFile = null;
        }

        private static string ConvertBlend(string path, CancellationToken token)
        {
            string cache = GetCacheDirectory();
            Directory.CreateDirectory(cache);
            string output = Path.Combine(cache, Guid.NewGuid().ToString("N") + ".glb");
            string blender = null;
            string association;
            using (var ext = Registry.ClassesRoot.OpenSubKey(".blend")) association = ext?.GetValue(null) as string;
            using (var key = string.IsNullOrWhiteSpace(association) ? null : Registry.ClassesRoot.OpenSubKey(association + @"\shell\open\command"))
            {
                var command = key?.GetValue(null) as string;
                if (!string.IsNullOrEmpty(command) && command.StartsWith("\""))
                {
                    var end = command.IndexOf('"', 1);
                    if (end > 1) blender = Path.Combine(Path.GetDirectoryName(command.Substring(1, end - 1)), "blender.exe");
                }
            }
            if (blender == null || !File.Exists(blender))
            {
                string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Blender Foundation");
                if (Directory.Exists(root)) blender = Directory.GetDirectories(root, "Blender*").OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase).Select(d => Path.Combine(d, "blender.exe")).FirstOrDefault(File.Exists);
            }
            if (blender == null || !File.Exists(blender)) throw new FileNotFoundException("Blender not found");
            token.ThrowIfCancellationRequested();
            // The Store distribution virtualizes the plugin directory. Copy the script to
            // a shared physical cache path so the separately launched Blender can read it.
            string script = output + ".py";
            File.Copy(Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "export-preview.py"), script);
            var start = new ProcessStartInfo {
                FileName = blender,
                Arguments = "--background --factory-startup --disable-autoexec " + Quote(path) + " --python-exit-code 1 --python " + Quote(script) + " -- " + Quote(output),
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = cache,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            start.EnvironmentVariables["TEMP"] = cache;
            start.EnvironmentVariables["TMP"] = cache;
            try
            {
                using (var process = Process.Start(start))
                using (token.Register(() => { try { if (!process.HasExited) process.Kill(); } catch { } }))
                {
                    var stdout = process.StandardOutput.ReadToEndAsync();
                    var stderr = process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(120000)) { try { process.Kill(); } catch { } throw new TimeoutException(); }
                    token.ThrowIfCancellationRequested();
                    if (process.ExitCode != 0 || !File.Exists(output) || new FileInfo(output).Length == 0) throw new IOException("Blender conversion failed (exit " + process.ExitCode + "): " + stdout.Result + " " + stderr.Result);
                }
                return output;
            }
            catch { TryDelete(output); throw; }
            finally { TryDelete(script); }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetCurrentPackageFamilyName(ref int length, StringBuilder name);

        private static string GetCacheDirectory()
        {
            // Optional local override is never bundled; useful for portable development.
            string overrideFile = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "preview-workspace.txt");
            if (File.Exists(overrideFile)) return Path.Combine(File.ReadAllText(overrideFile).Trim(), ".preview-cache");
            string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "Local");
            int length = 0;
            if (GetCurrentPackageFamilyName(ref length, null) == 122 && length > 1)
            {
                var family = new StringBuilder(length);
                if (GetCurrentPackageFamilyName(ref length, family) == 0)
                    return Path.Combine(local, "Packages", family.ToString(), "LocalCache", "QuickLook.Model3DViewer");
            }
            return Path.Combine(local, "QuickLook.Model3DViewer");
        }

        private static string Quote(string value) => "\"" + value.TrimEnd('\\') + "\"";
        private static void TryDelete(string path) { if (path != null) { try { File.Delete(path); } catch { } } }
    }
}
