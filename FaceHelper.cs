using Emgu.CV;
using Emgu.CV.Structure;
using System;
using System.Drawing;
using System.IO;

namespace dooraccess
{
    public static class FaceHelper
    {
        private static readonly CascadeClassifier classifier;

        static FaceHelper()
        {
            // 先在程序目录找
            string xmlPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "haarcascade_frontalface_default.xml");

            // 如果找不到，再在项目根目录找（开发环境下）
            if (!File.Exists(xmlPath))
            {
                xmlPath = Path.Combine(Environment.CurrentDirectory, "haarcascade_frontalface_default.xml");
            }

            if (!File.Exists(xmlPath))
            {
                throw new FileNotFoundException(
                    "找不到人脸检测模型文件！请将 haarcascade_frontalface_default.xml 放在程序目录下。",
                    xmlPath);
            }

            classifier = new CascadeClassifier(xmlPath);
        }

        public static Rectangle Detect(Image<Bgr, byte> frame)
        {
            Image<Gray, byte> gray = frame.Convert<Gray, byte>();
            Rectangle[] faces = classifier.DetectMultiScale(gray, 1.1, 4);
            return faces.Length > 0 ? faces[0] : Rectangle.Empty;
        }

        public static Image<Bgr, byte> Crop(Image<Bgr, byte> frame, Rectangle rect)
        {
            return frame.Copy(rect);
        }

        public static double Compare(Image<Bgr, byte> a, Image<Bgr, byte> b)
        {
            Image<Gray, byte> grayA = a.Convert<Gray, byte>();
            Image<Gray, byte> grayB = b.Convert<Gray, byte>();

            // 尺寸不一致时，先缩放到相同大小
            if (grayA.Width != grayB.Width || grayA.Height != grayB.Height)
            {
                grayB = grayB.Resize(grayA.Width, grayA.Height, Emgu.CV.CvEnum.Inter.Linear);
            }

            double diffSum = 0;
            int totalPixels = grayA.Width * grayA.Height;

            for (int y = 0; y < grayA.Height; y++)
            {
                for (int x = 0; x < grayA.Width; x++)
                {
                    int valA = grayA.Data[y, x, 0];
                    int valB = grayB.Data[y, x, 0];
                    diffSum += Math.Abs(valA - valB);
                }
            }

            double avgDiff = diffSum / totalPixels;
            return 1.0 - (avgDiff / 255.0);
        }
    }
}