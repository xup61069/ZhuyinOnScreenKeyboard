using System.Drawing;
using System.Drawing.Drawing2D;

namespace ZhuyinKeyboard
{
    internal static class Theme
    {
        internal static readonly Color Surface = Color.FromArgb(20, 20, 22);
        internal static readonly Color Key = Color.FromArgb(42, 42, 45);
        internal static readonly Color Utility = Color.FromArgb(32, 32, 35);
        internal static readonly Color Ink = Color.FromArgb(239, 239, 241);
        internal static readonly Color Muted = Color.FromArgb(177, 177, 184);
        internal static readonly Color Accent = Color.FromArgb(146, 223, 207);
        internal static readonly Color Selected = Color.FromArgb(79, 79, 85);
        internal static readonly Color Hover = Color.FromArgb(58, 58, 63);
        internal static readonly Color Border = Color.FromArgb(62, 62, 67);

        internal static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float diameter = radius * 2;
            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        internal static void Text(Graphics graphics, string text, Font font, Color color, Rectangle rectangle, System.Windows.Forms.TextFormatFlags flags)
        {
            System.Windows.Forms.TextRenderer.DrawText(graphics, text, font, rectangle, color,
                flags | System.Windows.Forms.TextFormatFlags.NoPadding | System.Windows.Forms.TextFormatFlags.NoPrefix);
        }

        internal sealed class MenuColors : System.Windows.Forms.ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Surface; } }
            public override Color MenuBorder { get { return Border; } }
            public override Color MenuItemSelected { get { return Hover; } }
            public override Color MenuItemBorder { get { return Border; } }
            public override Color MenuItemSelectedGradientBegin { get { return Hover; } }
            public override Color MenuItemSelectedGradientEnd { get { return Hover; } }
            public override Color CheckBackground { get { return Selected; } }
            public override Color CheckSelectedBackground { get { return Selected; } }
            public override Color CheckPressedBackground { get { return Selected; } }
            public override Color ImageMarginGradientBegin { get { return Surface; } }
            public override Color ImageMarginGradientMiddle { get { return Surface; } }
            public override Color ImageMarginGradientEnd { get { return Surface; } }
            public override Color SeparatorDark { get { return Border; } }
            public override Color SeparatorLight { get { return Border; } }
        }
    }
}
