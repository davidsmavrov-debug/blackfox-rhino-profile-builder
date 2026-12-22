// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace BlackFox.ProfileRhino
{
    public static class ProfileIcons
    {
        public static Bitmap Draw(int size, string feature)
        {
            var bitmap = new Bitmap(size,size);
            using(var g=Graphics.FromImage(bitmap))
            using(var background=new SolidBrush(Color.FromArgb(21,46,74)))
            using(var steel=new SolidBrush(Color.FromArgb(229,241,252)))
            using(var accent=new SolidBrush(Color.FromArgb(76,190,251)))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.ScaleTransform(size/24f,size/24f);
                g.FillEllipse(background,0,0,24,24);
                g.FillPolygon(steel,new [] { new PointF(5,5),new PointF(19,5),new PointF(19,8),
                    new PointF(14,9),new PointF(14,15),new PointF(19,16),new PointF(19,19),
                    new PointF(5,19),new PointF(5,16),new PointF(10,15),new PointF(10,9),new PointF(5,8) });
                if(feature=="Catalog") g.FillRectangle(accent,17,10,5,4);
                else if(feature=="Member") g.FillRectangle(accent,9,20,7,2);
                else if(feature=="Revolve") g.FillEllipse(accent,2,9,5,5);
                else if(feature=="Assembly") g.FillRectangle(accent,1,13,5,4);
                else if(feature=="Quantities") g.FillRectangle(accent,16,18,6,3);
            }
            return bitmap;
        }

        public static Icon CreateIcon()
        {
            using(var image=Draw(32,""))
            {
                var handle=image.GetHicon();
                try { using(var icon=Icon.FromHandle(handle)) return (Icon)icon.Clone(); }
                finally { DestroyIcon(handle); }
            }
        }

        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr handle);
    }
}
