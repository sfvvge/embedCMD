using Microsoft.VisualStudio.Shell;
using System;
using System.Runtime.InteropServices;

namespace embedCMD
{
    /// <summary>
    /// This class implements the tool window exposed by this package and hosts a user control.
    /// </summary>
    /// <remarks>
    /// In Visual Studio tool windows are composed of a frame (implemented by the shell) and a pane,
    /// usually implemented by the package implementer.
    /// This class derives from the ToolWindowPane class provided by the Managed Package Framework (MPF)
    /// </remarks>
    [Guid("F685E5F9-7A8E-4D56-9B4D-4C89C8C5E2C4")]
    public class TerminalToolWindow : ToolWindowPane
    {
        private TerminalToolWindowControl terminalControl;

        /// <summary>
        /// Initializes a new instance of the <see cref="TerminalToolWindow"/> class.
        /// </summary>
        public TerminalToolWindow() : base(null)
        {
            this.Caption = "embedCMD";

            // This is the user control hosted by the tool window; Note that, even if this class implements IDisposable,
            // we are not calling Dispose on this object. This is because ToolWindowPane calls Dispose on
            // the object returned by the Content property.
            terminalControl = new TerminalToolWindowControl();
            this.Content = terminalControl;
        }

        /// <summary>
        /// 터미널 컨트롤에 접근할 수 있는 속성
        /// </summary>
        public TerminalToolWindowControl TerminalControl => terminalControl;
    }
}