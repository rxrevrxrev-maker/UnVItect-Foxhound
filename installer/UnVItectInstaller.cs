// One-click installer for unVItect (based on Foxhound / VIctory).
// Downloads the latest unVItect release from GitHub, installs missing VC++ Runtime,
// D3D12 Agility SDK (on Windows 10), Streamline (DLSS) / FidelityFX (FSR) SDKs,
// creates a Desktop shortcut and starts unVItect.exe.
// Built by scripts\build-installer.ps1 with .NET Framework 4 csc.exe (C# 5).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("unVItect Setup")]
[assembly: AssemblyProduct("unVItect Installer")]
[assembly: AssemblyDescription("One-click installer for unVItect GTA VI Launcher (based on Foxhound)")]
[assembly: AssemblyCompany("unVItect")]
[assembly: AssemblyCopyright("GPL-3.0-or-later")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace UnVItectSetup
{
    static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(9, 11, 17);
        public static readonly Color Panel = Color.FromArgb(16, 20, 31);
        public static readonly Color Line = Color.FromArgb(46, 54, 78);
        public static readonly Color Text = Color.FromArgb(241, 244, 252);
        public static readonly Color Dim = Color.FromArgb(156, 168, 198);
        public static readonly Color Accent = Color.FromArgb(255, 46, 126);
        public static readonly Color Cyan = Color.FromArgb(0, 229, 255);
        public static readonly Color Good = Color.FromArgb(46, 229, 157);
    }

    static class Native
    {
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DisplayDevice
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern bool EnumDisplayDevicesW(string lpDevice, int iDevNum, ref DisplayDevice lpDisplayDevice, int dwFlags);

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        public class ShellLinkObject { }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        public interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cchMaxPath, IntPtr pfd, int fFlags);
            void GetIDList(out IntPtr ppidl);
            void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cchMaxName);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cchMaxPath);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cchMaxPath);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
            void GetHotkey(out short pwHotkey);
            void SetHotkey(short wHotkey);
            void GetShowCmd(out int piShowCmd);
            void SetShowCmd(int iShowCmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cchIconPath, out int piIcon);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
            void Resolve(IntPtr hwnd, int fFlags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
        }

        public static bool HasNvidiaRtx()
        {
            try
            {
                DisplayDevice dd = new DisplayDevice();
                dd.cb = Marshal.SizeOf(typeof(DisplayDevice));
                for (int i = 0; EnumDisplayDevicesW(null, i, ref dd, 0); i++)
                {
                    if ((dd.StateFlags & 1) != 0 && dd.DeviceString != null &&
                        dd.DeviceString.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            catch { }
            return false;
        }
    }

    static class Trust
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct FileInfo { public uint Size; public string Path; public IntPtr Handle; public IntPtr Subject; }
        [StructLayout(LayoutKind.Sequential)]
        struct Data
        {
            public uint Size; public IntPtr Policy, Sip; public uint Ui, Revocation, Choice; public IntPtr File;
            public uint StateAction; public IntPtr State, Url; public uint ProvFlags, UiContext; public IntPtr Settings;
        }
        [DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
        static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid action, ref Data data);
        static readonly Guid GenericVerifyV2 = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

        public static bool SignedBy(string path, string signer)
        {
            FileInfo file = new FileInfo { Size = (uint)Marshal.SizeOf(typeof(FileInfo)), Path = path };
            IntPtr ptr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(FileInfo)));
            bool ok;
            try
            {
                Marshal.StructureToPtr(file, ptr, false);
                Data d = new Data { Size = (uint)Marshal.SizeOf(typeof(Data)), Ui = 2, Choice = 1, File = ptr, StateAction = 1, ProvFlags = 0x10 | 0x1000 };
                ok = WinVerifyTrust(IntPtr.Zero, GenericVerifyV2, ref d) == 0;
                d.StateAction = 2;
                WinVerifyTrust(IntPtr.Zero, GenericVerifyV2, ref d);
                Marshal.DestroyStructure(ptr, typeof(FileInfo));
            }
            finally { Marshal.FreeHGlobal(ptr); }
            if (!ok) return false;
            try { return X509Certificate.CreateFromSignedFile(path).Subject.IndexOf(signer, StringComparison.OrdinalIgnoreCase) >= 0; }
            catch { return false; }
        }
    }

    class InstallerForm : Form
    {
        const string Repo = "rxrevrxrev-maker/UnVItect-Foxhound";
        TextBox pathBox, logBox;
        CheckBox chkDownload, chkVcRedist, chkD3d12, chkSdks, chkShortcut;
        Button browseBtn, installBtn;
        ProgressBar bar;
        Label statusLbl;
        bool busy;

        public InstallerForm()
        {
            Text = "unVItect Setup (based on Foxhound)";
            ClientSize = new Size(640, 470);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 9.5f);

            Label title = new Label();
            title.Text = "unVItect — GTA VI PC Launcher & Optimizer";
            title.Font = new Font("Segoe UI Semibold", 13.5f);
            title.ForeColor = Theme.Text;
            title.Location = new Point(22, 18);
            title.AutoSize = true;

            Label sub = new Label();
            sub.Text = "Based on Foxhound (VIctory). Automatic download and one-click PC setup.";
            sub.ForeColor = Theme.Cyan;
            sub.Location = new Point(24, 46);
            sub.AutoSize = true;

            Label pathLbl = new Label();
            pathLbl.Text = "Install folder:";
            pathLbl.ForeColor = Theme.Dim;
            pathLbl.Location = new Point(22, 82);
            pathLbl.AutoSize = true;

            pathBox = new TextBox();
            pathBox.Location = new Point(22, 104);
            pathBox.Size = new Size(498, 25);
            pathBox.BackColor = Theme.Panel;
            pathBox.ForeColor = Theme.Text;
            pathBox.BorderStyle = BorderStyle.FixedSingle;
            pathBox.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\unVItect");

            browseBtn = MakeButton("Browse...", false);
            browseBtn.Location = new Point(528, 103);
            browseBtn.Size = new Size(90, 27);
            browseBtn.Click += delegate
            {
                using (FolderBrowserDialog d = new FolderBrowserDialog())
                {
                    d.SelectedPath = pathBox.Text;
                    if (d.ShowDialog(this) == DialogResult.OK) pathBox.Text = d.SelectedPath;
                }
            };

            chkDownload = MakeCheck("Download latest unVItect.exe + optimized victory.exe from GitHub", true, 22, 142);
            chkVcRedist = MakeCheck("Install Microsoft VC++ 2015-2022 x64 Runtime (if missing)", true, 22, 168);
            chkD3d12 = MakeCheck("Install D3D12 Agility SDK (needed for Windows 10)", true, 22, 194);
            chkSdks = MakeCheck("Download NVIDIA Streamline (DLSS) & AMD FidelityFX (FSR) SDKs", true, 22, 220);
            chkShortcut = MakeCheck("Create Desktop shortcut and launch unVItect after install", true, 22, 246);

            bar = new ProgressBar();
            bar.Location = new Point(22, 280);
            bar.Size = new Size(596, 14);
            bar.Minimum = 0;
            bar.Maximum = 100;

            statusLbl = new Label();
            statusLbl.Text = "Ready to install.";
            statusLbl.ForeColor = Theme.Dim;
            statusLbl.Location = new Point(22, 300);
            statusLbl.Size = new Size(460, 22);

            installBtn = MakeButton("Install", true);
            installBtn.Location = new Point(498, 298);
            installBtn.Size = new Size(120, 32);
            installBtn.Click += delegate { StartInstall(); };

            logBox = new TextBox();
            logBox.Multiline = true;
            logBox.ReadOnly = true;
            logBox.ScrollBars = ScrollBars.Vertical;
            logBox.BackColor = Theme.Panel;
            logBox.ForeColor = Theme.Text;
            logBox.BorderStyle = BorderStyle.FixedSingle;
            logBox.Font = new Font("Consolas", 8.5f);
            logBox.Location = new Point(22, 338);
            logBox.Size = new Size(596, 114);

            Controls.AddRange(new Control[] {
                title, sub, pathLbl, pathBox, browseBtn,
                chkDownload, chkVcRedist, chkD3d12, chkSdks, chkShortcut,
                bar, statusLbl, installBtn, logBox
            });
        }

        CheckBox MakeCheck(string text, bool checked_, int x, int y)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.Checked = checked_;
            c.AutoSize = true;
            c.ForeColor = Theme.Text;
            c.Location = new Point(x, y);
            return c;
        }

        Button MakeButton(string text, bool accent)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = accent ? Theme.Accent : Theme.Line;
            b.BackColor = accent ? Theme.Accent : Theme.Panel;
            b.ForeColor = Color.White;
            b.Font = new Font("Segoe UI Semibold", 9.5f);
            return b;
        }

        void Ui(Action a)
        {
            try { if (IsHandleCreated) BeginInvoke(a); } catch { }
        }

        void Log(string msg)
        {
            Ui(delegate
            {
                logBox.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg + "\r\n");
            });
        }

        void Progress(int pct, string text)
        {
            Ui(delegate
            {
                bar.Value = Math.Max(0, Math.Min(100, pct));
                statusLbl.Text = text;
            });
        }

        void StartInstall()
        {
            if (busy) return;
            string dest = pathBox.Text.Trim();
            if (dest.Length == 0) { MessageBox.Show(this, "Choose an install folder.", "unVItect Setup"); return; }
            bool doDl = chkDownload.Checked, doVc = chkVcRedist.Checked, doD3d = chkD3d12.Checked, doSdk = chkSdks.Checked, doLink = chkShortcut.Checked;
            busy = true;
            installBtn.Enabled = false;
            browseBtn.Enabled = false;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                    Directory.CreateDirectory(dest);
                    if (doDl)
                    {
                        Progress(10, "Downloading unVItect package...");
                        InstallReleaseBundle(dest);
                    }
                    if (doVc && !File.Exists(Path.Combine(Environment.SystemDirectory, "vcruntime140_1.dll")))
                    {
                        Progress(45, "Installing VC++ 2015-2022 x64 Runtime...");
                        InstallVcRedist();
                    }
                    string victory = Path.Combine(dest, "victory.exe");
                    if (doD3d && File.Exists(victory) && !File.Exists(Path.Combine(Path.Combine(dest, "D3D12"), "D3D12Core.dll")))
                    {
                        Progress(60, "Installing D3D12 Agility SDK...");
                        RunCmd(victory, "get-d3d12", dest);
                    }
                    if (doSdk)
                    {
                        string localVictory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "victory");
                        if (Native.HasNvidiaRtx())
                        {
                            string slDir = Path.Combine(localVictory, @"nvidia-sdk\Streamline\bin\x64");
                            if (!File.Exists(Path.Combine(slDir, "sl.interposer.dll")))
                            {
                                Progress(72, "Downloading NVIDIA Streamline SDK (DLSS)...");
                                InstallGithubSdk("Streamline SDK", "NVIDIA-RTX/Streamline", "sl.interposer.dll", "NVIDIA", slDir);
                            }
                        }
                        string ffxDir = Path.Combine(localVictory, "amd-fidelityfx");
                        if (!File.Exists(Path.Combine(ffxDir, "amd_fidelityfx_upscaler_dx12.dll")))
                        {
                            Progress(84, "Downloading AMD FidelityFX SDK (FSR)...");
                            InstallGithubSdk("FidelityFX SDK", "GPUOpen-LibrariesAndSDKs/FidelityFX-SDK", "amd_fidelityfx_upscaler_dx12.dll", "Advanced Micro Devices", ffxDir);
                        }
                    }
                    string launcherExe = Path.Combine(dest, "unVItect.exe");
                    if (doLink && File.Exists(launcherExe))
                    {
                        Progress(95, "Creating Desktop shortcut...");
                        CreateShortcut(launcherExe, dest);
                    }
                    Progress(100, "Install complete!");
                    Log("Done. Installed in " + dest);
                    Ui(delegate
                    {
                        statusLbl.ForeColor = Theme.Good;
                        if (doLink && File.Exists(launcherExe))
                        {
                            Process.Start(new ProcessStartInfo(launcherExe) { WorkingDirectory = dest });
                            Close();
                        }
                        else
                        {
                            MessageBox.Show(this, "unVItect installed to:\n" + dest, "unVItect Setup", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                    });
                }
                catch (Exception ex)
                {
                    Log("ERROR: " + ex.Message);
                    Progress(0, "Installation failed.");
                    Ui(delegate
                    {
                        statusLbl.ForeColor = Theme.Accent;
                        MessageBox.Show(this, ex.Message, "unVItect Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    });
                }
                finally
                {
                    Ui(delegate { busy = false; installBtn.Enabled = true; browseBtn.Enabled = true; });
                }
            });
        }

        void InstallReleaseBundle(string dest)
        {
            string beside = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "unvitect-windows-x64.zip");
            string tmpZip = Path.Combine(Path.GetTempPath(), "unvitect_bundle_" + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                if (File.Exists(beside))
                {
                    Log("Found local archive: " + beside);
                    File.Copy(beside, tmpZip, true);
                }
                else
                {
                    using (HttpClient client = NewClient())
                    {
                        string url = "https://github.com/" + Repo + "/releases/latest/download/unvitect-windows-x64.zip";
                        Log("Downloading " + url);
                        try
                        {
                            byte[] data = client.GetByteArrayAsync(url).Result;
                            File.WriteAllBytes(tmpZip, data);
                            Log(string.Format("Downloaded {0:0.0} MB.", data.Length / (1024.0 * 1024.0)));
                        }
                        catch (Exception firstErr)
                        {
                            Log("Direct release URL failed (" + firstErr.GetBaseException().Message + "). Checking GitHub API...");
                            try
                            {
                                string json = client.GetStringAsync("https://api.github.com/repos/" + Repo + "/releases/latest").Result;
                                Match m = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+unvitect[^\"]*\\.zip)\"", RegexOptions.IgnoreCase);
                                if (!m.Success) m = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+\\.zip)\"", RegexOptions.IgnoreCase);
                                if (!m.Success) throw new Exception("No release zip found on GitHub.");
                                byte[] data = client.GetByteArrayAsync(m.Groups[1].Value).Result;
                                File.WriteAllBytes(tmpZip, data);
                            }
                            catch (Exception apiErr)
                            {
                                throw new Exception("Could not download release from GitHub (" + Repo + "). If the repository is Private, switch it to Public or place unvitect-windows-x64.zip next to this installer.\n\nDetails: " + apiErr.GetBaseException().Message);
                            }
                        }
                    }
                }
                using (ZipArchive arc = ZipFile.OpenRead(tmpZip))
                {
                    foreach (ZipArchiveEntry entry in arc.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name)) continue;
                        string outPath = Path.GetFullPath(Path.Combine(dest, entry.FullName));
                        if (!outPath.StartsWith(Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase)) continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
                        entry.ExtractToFile(outPath, true);
                    }
                }
                Log("Extracted unVItect.exe and victory.exe to " + dest);
            }
            finally
            {
                try { if (File.Exists(tmpZip)) File.Delete(tmpZip); } catch { }
            }
        }

        void InstallVcRedist()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "vc_redist_" + Guid.NewGuid().ToString("N") + ".exe");
            try
            {
                using (HttpClient c = NewClient())
                {
                    Log("Downloading Microsoft VC++ x64 Runtime...");
                    File.WriteAllBytes(tmp, c.GetByteArrayAsync("https://aka.ms/vs/17/release/vc_redist.x64.exe").Result);
                }
                int code = RunCmd(tmp, "/install /quiet /norestart", Path.GetTempPath());
                Log("VC++ Runtime installer exited with code " + code);
            }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
        }

        void InstallGithubSdk(string label, string ghRepo, string marker, string signer, string dest)
        {
            using (HttpClient c = NewClient())
            {
                Log("Fetching " + label + " from " + ghRepo + "...");
                string json = c.GetStringAsync("https://api.github.com/repos/" + ghRepo + "/releases/latest").Result;
                string zipUrl = null;
                foreach (Match m in Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+\\.zip)\"", RegexOptions.IgnoreCase))
                {
                    string u = m.Groups[1].Value;
                    string lu = u.ToLowerInvariant();
                    if (lu.Contains("aarch64") || lu.Contains("arm64") || lu.Contains("-source.zip")) continue;
                    zipUrl = u;
                    break;
                }
                if (zipUrl == null)
                {
                    Match zm = Regex.Match(json, "\"zipball_url\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
                    if (zm.Success) zipUrl = zm.Groups[1].Value;
                }
                if (zipUrl == null) throw new Exception("No archive found for " + label);
                string tmpZip = Path.Combine(Path.GetTempPath(), "sdk_" + Guid.NewGuid().ToString("N") + ".zip");
                string tmpDir = Path.Combine(Path.GetTempPath(), "sdk_dir_" + Guid.NewGuid().ToString("N"));
                try
                {
                    File.WriteAllBytes(tmpZip, c.GetByteArrayAsync(zipUrl).Result);
                    ZipFile.ExtractToDirectory(tmpZip, tmpDir);
                    string[] hits = Directory.GetFiles(tmpDir, marker, SearchOption.AllDirectories);
                    string src = null;
                    foreach (string h in hits)
                    {
                        string l = h.ToLowerInvariant();
                        if (l.Contains("\\development\\") || l.Contains("\\arm64\\") || l.Contains("\\x86\\")) continue;
                        src = Path.GetDirectoryName(h);
                        break;
                    }
                    if (src == null && hits.Length > 0) src = Path.GetDirectoryName(hits[0]);
                    if (src == null) throw new Exception(marker + " not found in " + label);
                    Directory.CreateDirectory(dest);
                    foreach (string f in Directory.GetFiles(src, "*", SearchOption.TopDirectoryOnly))
                    {
                        if (Path.GetExtension(f).Equals(".dll", StringComparison.OrdinalIgnoreCase) && !Trust.SignedBy(f, signer)) continue;
                        File.Copy(f, Path.Combine(dest, Path.GetFileName(f)), true);
                    }
                    if (!File.Exists(Path.Combine(dest, marker))) throw new Exception(marker + " failed signature verification");
                    Log(label + " installed to " + dest);
                }
                finally
                {
                    try { if (File.Exists(tmpZip)) File.Delete(tmpZip); } catch { }
                    try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
                }
            }
        }

        static HttpClient NewClient()
        {
            HttpClient c = new HttpClient();
            c.Timeout = TimeSpan.FromMinutes(10);
            c.DefaultRequestHeaders.Add("User-Agent", "unVItect-Setup");
            return c;
        }

        int RunCmd(string exe, string args, string dir)
        {
            ProcessStartInfo psi = new ProcessStartInfo(exe, args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WorkingDirectory = dir;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            using (Process p = new Process { StartInfo = psi })
            {
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) Log(e.Data); };
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) Log(e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                p.WaitForExit();
                return p.ExitCode;
            }
        }

        static void CreateShortcut(string exePath, string workDir)
        {
            string linkPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "unVItect.lnk");
            Native.IShellLinkW link = (Native.IShellLinkW)new Native.ShellLinkObject();
            link.SetPath(exePath);
            link.SetWorkingDirectory(workDir);
            link.SetDescription("unVItect GTA VI Launcher");
            ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Save(linkPath, false);
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            Native.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new InstallerForm());
        }
    }
}
