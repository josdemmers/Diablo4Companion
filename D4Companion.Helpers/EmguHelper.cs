using Emgu.CV;
using Emgu.CV.CvEnum;
using System.Drawing;

namespace D4Companion.Helpers
{
    public static class EmguHelper
    {
        public static Mat Crop(Mat source, Rectangle area)
        {
            using var view = new Mat(source, area);
            return view.Clone();
        }

        public static Mat GrayToBgr(Mat source)
        {
            var result = new Mat();
            CvInvoke.CvtColor(source, result, ColorConversion.Gray2Bgr);
            return result;
        }

        public static Mat LoadGray(string fileName)
        {
            using var color = new Mat(fileName, ImreadModes.ColorBgr);
            return ToGray(color);
        }

        public static Mat ThresholdInv(Mat source, double threshold, double maxValue)
        {
            var result = new Mat();
            CvInvoke.Threshold(source, result, threshold, maxValue, ThresholdType.BinaryInv);
            return result;
        }

        // Do not use Bitmap.ToMat() here, it does not support Format32bppPArgb screen captures.
        public static Mat ToBgr(Bitmap bitmap)
        {
            var data = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size),
                System.Drawing.Imaging.ImageLockMode.ReadOnly,
                System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            try
            {
                using var view = new Mat(data.Height, data.Width, DepthType.Cv8U, 3, data.Scan0, data.Stride);
                return view.Clone();
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }

        // Mat.ToBitmap() passes only the native data pointer on, so the GC can free the Mat while
        // its pixels are being copied (AccessViolation). Keep the Mat alive until the copy is done.
        public static Bitmap ToBitmap(Mat mat)
        {
            var bitmap = mat.ToBitmap();
            GC.KeepAlive(mat);
            return bitmap;
        }

        public static Mat ToGray(Mat source)
        {
            var result = new Mat();
            CvInvoke.CvtColor(source, result, ColorConversion.Bgr2Gray);
            return result;
        }
    }
}
