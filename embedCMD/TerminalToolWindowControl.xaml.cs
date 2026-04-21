using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace embedCMD
{
    public partial class TerminalToolWindowControl : System.Windows.Controls.UserControl
    {
        [DllImport("user32.dll")]
        public static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        public static extern IntPtr FindWindowEx(IntPtr parentHandle, IntPtr childAfter, string className, string windowTitle);

        const int SW_MAXIMIZE = 3;
        const uint WM_CHAR = 0x0102;
        const uint WM_KEYDOWN = 0x0100;
        const uint WM_KEYUP = 0x0101;
        const int VK_RETURN = 0x0D;

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hwnd, out RECT lpRect);

        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private System.Windows.Forms.Panel terminalPanel;
        private Process embeddedTerminalProcess;
        private System.Windows.Forms.Label errorLabel;
        private System.Windows.Forms.Button startButton;

        public TerminalToolWindowControl()
        {
            InitializeComponent();
            InitializeTerminalHost();
            
            // 자동 시작 제거 - 이제 Start 버튼으로만 시작
        }

        private void InitializeTerminalHost()
        {
            // Windows Forms Panel 생성
            terminalPanel = new System.Windows.Forms.Panel
            {
                BackColor = Color.Black,
                Dock = DockStyle.Fill
            };

            // Start 버튼 생성
            startButton = new System.Windows.Forms.Button
            {
                Text = "Start Terminal",
                ForeColor = Color.White,
                BackColor = Color.DarkGreen,
                Font = new Font(new FontFamily("Consolas"), 12, System.Drawing.FontStyle.Bold),
                Size = new System.Drawing.Size(150, 40),
                Location = new System.Drawing.Point(10, 10),
                Visible = true
            };
            startButton.Click += (s, e) => {
                string solutionPath = GetSolutionPath();
                // 기본적으로 Windows Terminal을 시도하고, 없으면 CMD를 시도하도록 구성 가능
                StartEmbeddedTerminal("wt.exe", solutionPath);
            };

            // 로그 표시용 라벨 생성
            errorLabel = new System.Windows.Forms.Label
            {
                Text = "Click 'Start Terminal' button to launch terminal.",
                ForeColor = Color.LimeGreen,
                BackColor = Color.Black,
                Font = new Font(new FontFamily("Consolas"), 10),
                AutoSize = false,
                Size = new System.Drawing.Size(400, 30),
                Location = new System.Drawing.Point(10, 60),
                Visible = true
            };

            terminalPanel.Controls.Add(startButton);
            terminalPanel.Controls.Add(errorLabel);

            // WindowsFormsHost에 Panel 추가
            terminalHost.Child = terminalPanel;
        }


        private void StartEmbeddedTerminal(string executable, string solutionPath)
        {
            try
            {
                // 기존 프로세스가 있으면 종료
                StopEmbeddedTerminal();

                string arguments = "";
                string processName = "";

                // 실행 파일에 따른 인자 및 프로세스 이름 설정
                if (executable.ToLower().Contains("wt.exe"))
                {
                    processName = "WindowsTerminal";
                    // wt.exe는 -d 옵션으로 시작 디렉토리 지정 가능
                    if (!string.IsNullOrEmpty(solutionPath))
                    {
                        arguments = $"-d \"{solutionPath}\"";
                    }
                }
                else if (executable.ToLower().Contains("powershell.exe"))
                {
                    processName = "powershell";
                    if (!string.IsNullOrEmpty(solutionPath))
                    {
                        arguments = $"-NoExit -Command \"Set-Location '{solutionPath}'\"";
                    }
                }
                else if (executable.ToLower().Contains("cmd.exe"))
                {
                    processName = "cmd";
                    if (!string.IsNullOrEmpty(solutionPath))
                    {
                        arguments = $"/K \"cd /d {solutionPath}\"";
                    }
                }
                else
                {
                    processName = System.IO.Path.GetFileNameWithoutExtension(executable);
                }

                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = executable,
                    Arguments = arguments,
                    UseShellExecute = true
                };

                // 작업 디렉토리 설정 (기본)
                if (!string.IsNullOrEmpty(solutionPath))
                {
                    startInfo.WorkingDirectory = solutionPath;
                }

                Process.Start(startInfo);

                // 프로세스 찾기 및 임베딩 (4초 대기)
                bool embedded = false;
                for (int attempt = 0; attempt < 40; attempt++)
                {
                    Thread.Sleep(100);
                    
                    Process[] processes = Process.GetProcessesByName(processName);
                    foreach (Process process in processes)
                    {
                        // 메인 윈도우 핸들이 있고, 아직 부모가 없는(임베드되지 않은) 프로세스 우선 탐색
                        if (process.MainWindowHandle != IntPtr.Zero)
                        {
                            // 이미 다른 곳에 박혀있는지 확인 (간단하게 체크)
                            IntPtr previousParent = SetParent(process.MainWindowHandle, terminalPanel.Handle);

                            if (previousParent != IntPtr.Zero)
                            {
                                // 성공적으로 임베드됨
                                SetWindowPos(process.MainWindowHandle, IntPtr.Zero,
                                           -10, -10, terminalPanel.Width + 20, terminalPanel.Height + 20, 0);

                                terminalPanel.Resize += (s, args) =>
                                {
                                    if (!process.HasExited && process.MainWindowHandle != IntPtr.Zero)
                                    {
                                        SetWindowPos(process.MainWindowHandle, IntPtr.Zero,
                                                   -10, -10, terminalPanel.Width + 20, terminalPanel.Height + 20, 0);
                                    }
                                };
                                
                                embeddedTerminalProcess = process;
                                embedded = true;
                                ShowLog($"{processName} embedded successfully at {solutionPath}");
                                break;
                            }
                        }
                    }
                    if (embedded) break;
                }

                if (!embedded)
                {
                    ShowLog($"Failed to embed {processName}.");
                }
            }
            catch (Exception ex)
            {
                ShowLog($"Terminal start error: {ex.Message}");
            }
        }

        private bool TryFindAndEmbedExistingProcess(string executable, string terminalType)
        {
            try
            {
                // Windows Terminal의 경우 실제 프로세스 이름은 WindowsTerminal
                string processName = executable.Contains("wt.exe") ? "WindowsTerminal" : System.IO.Path.GetFileNameWithoutExtension(executable);
                Process[] processes = Process.GetProcessesByName(processName);

                foreach (Process process in processes)
                {
                    if (process.MainWindowHandle != IntPtr.Zero)
                    {
                        IntPtr previousParent = SetParent(process.MainWindowHandle, terminalPanel.Handle);

                        if (previousParent != IntPtr.Zero)
                        {
                            SetWindowPos(process.MainWindowHandle, IntPtr.Zero,
                                       0, 0, terminalPanel.Width, terminalPanel.Height, 0);
                            embeddedTerminalProcess = process;
                            return true; // 성공
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ShowLog($"Terminal start error: {ex.Message}");
            }
            return false; // 실패
        }

        private void StopEmbeddedTerminal()
        {
            try
            {
                if (embeddedTerminalProcess != null && !embeddedTerminalProcess.HasExited)
                {
                    embeddedTerminalProcess.Kill();
                    embeddedTerminalProcess = null;
                }
            }
            catch (Exception ex)
            {
                ShowLog($"Terminal start error: {ex.Message}");
            }
        }

        /// <summary>
        /// 임베드된 터미널에 명령어를 전송합니다.
        /// </summary>
        /// <param name="command">전송할 명령어</param>
        public void SendCommand(string command)
        {
            if (embeddedTerminalProcess == null || embeddedTerminalProcess.HasExited)
            {
                return;
            }

            try
            {
                // SendKeys로 글자 하나씩 입력
                System.Windows.Forms.SendKeys.Send(command);
                System.Windows.Forms.SendKeys.Send("{ENTER}");
            }
            catch (Exception ex)
            {
                ShowLog($"Command send error: {ex.Message}");
            }
        }

        /// <summary>
        /// 현재 솔루션 디렉토리로 이동하는 명령어를 전송합니다.
        /// </summary>
        public void GoToSolutionDirectory()
        {
            try
            {
                string solutionPath = GetSolutionPath();
                if (!string.IsNullOrEmpty(solutionPath))
                {
                    SendCommand($"cd /d \"{solutionPath}\"");
                }
                else
                {
                    SendCommand("echo No solution is open.");
                }
            }
            catch (Exception ex)
            {
                SendCommand($"echo Error: {ex.Message}");
            }
        }

        private string GetSolutionPath()
        {
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                
                // EnvDTE를 통해 솔루션 경로 가져오기
                var dte = Package.GetGlobalService(typeof(EnvDTE.DTE)) as EnvDTE.DTE;
                if (dte?.Solution?.FullName != null && !string.IsNullOrEmpty(dte.Solution.FullName))
                {
                    return System.IO.Path.GetDirectoryName(dte.Solution.FullName);
                }

                // IVsSolution을 통해 솔루션 경로 가져오기
                var solution = Package.GetGlobalService(typeof(SVsSolution)) as IVsSolution;
                if (solution != null)
                {
                    string solutionDir, solutionFile, solutionUserOptions;
                    if (solution.GetSolutionInfo(out solutionDir, out solutionFile, out solutionUserOptions) == 0)
                    {
                        if (!string.IsNullOrEmpty(solutionDir))
                        {
                            return solutionDir;
                        }
                    }
                }
            }
            catch
            {
                // 오류 시 null 반환
            }

            return null;
        }

        /// <summary>
        /// 컨테이너에 로그 메시지를 기록합니다. (터미널이 닫히면 보임)
        /// </summary>
        /// <param name="message">기록할 메시지</param>
        private void ShowLog(string message)
        {
            if (errorLabel != null)
            {
                errorLabel.Text += $"[{DateTime.Now:HH:mm:ss}] {message}\r\n";
            }
        }

        /// <summary>
        /// 터미널 상태를 확인합니다.
        /// </summary>
        /// <returns>터미널이 실행 중이면 true</returns>
        public bool IsTerminalRunning()
        {
            return embeddedTerminalProcess != null && !embeddedTerminalProcess.HasExited;
        }

        /// <summary>
        /// 터미널이 명령어를 받을 준비가 되었는지 확인합니다.
        /// </summary>
        /// <returns>터미널이 준비되었으면 true</returns>
        private bool IsTerminalReady()
        {
            if (embeddedTerminalProcess == null || embeddedTerminalProcess.HasExited)
                return false;

            try
            {
                // 프로세스가 아직 시작 중이면 false
                if (embeddedTerminalProcess.StartTime > DateTime.Now.AddSeconds(-1))
                    return false;

                // 창 핸들이 유효하면 준비된 것으로 간주
                return embeddedTerminalProcess.MainWindowHandle != IntPtr.Zero;
            }
            catch
            {
                return false;
            }
        }

    }
}