using CommunityToolkit.Mvvm.Messaging.Messages;
using System.Drawing;
using Windows.Win32.Foundation;

namespace D4Companion.Messages
{
    public class DebugScreenCloseRequestMessage
    {

    }

    public class DebugScreenChangedMessage(DebugScreenChangedMessageParams debugScreenChangedMessageParams) : ValueChangedMessage<DebugScreenChangedMessageParams>(debugScreenChangedMessageParams)
    {

    }

    public class DebugScreenChangedMessageParams
    {
        /// <summary>
        /// Handle of the debug screen window. HWND.Null when the debug screen is closed.
        /// </summary>
        public HWND WindowHandle { get; set; }
        public string? ImagePath { get; set; }
    }

    public class MouseUpdatedMessage(MouseUpdatedMessageParams mouseUpdatedMessageParams) : ValueChangedMessage<MouseUpdatedMessageParams>(mouseUpdatedMessageParams)
    {

    }

    public class MouseUpdatedMessageParams
    {
        public int CoordsMouseX { get; set; }
        public int CoordsMouseY { get; set; }
    }

    public class ScreenCaptureReadyMessage(ScreenCaptureReadyMessageParams screenCaptureReadyMessageParams) : ValueChangedMessage<ScreenCaptureReadyMessageParams>(screenCaptureReadyMessageParams)
    {
    }

    public class ScreenCaptureReadyMessageParams
    {
        public Bitmap? CurrentScreen { get; set; }
    }

    public class TakeScreenshotRequestedMessage
    {

    }

    public class WindowHandleUpdatedMessage(WindowHandleUpdatedMessageParams windowHandleUpdatedMessageParams) : ValueChangedMessage<WindowHandleUpdatedMessageParams>(windowHandleUpdatedMessageParams)
    {

    }

    public class WindowHandleUpdatedMessageParams
    {
        public HWND WindowHandle { get; set; }
    }
}
