using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace TransportX
{
    public readonly record struct ColorRgba(ColorRgb Color, float Alpha)
    {
        public static readonly ColorRgba Black = new(ColorRgb.Black, 1);
        public static readonly ColorRgba White = new(ColorRgb.White, 1);
        public static readonly ColorRgba Transparent = new(ColorRgb.Black, 0);


        public Vector4 Linear => new(Color.Linear, Alpha);
        public Vector4 Srgb => new(Color.Srgb, Alpha);

        public ColorRgba(Vector4 linear) : this(new ColorRgb(linear.AsVector3()), linear.W)
        {
        }

        public static ColorRgba FromSrgb(Vector3 srgb, float alpha)
        {
            ColorRgb rgb = ColorRgb.FromSrgb(srgb);
            return new ColorRgba(rgb, alpha);
        }

        public static ColorRgba FromSrgb(Vector4 srgb)
        {
            ColorRgb rgb = ColorRgb.FromSrgb(srgb.AsVector3());
            return new ColorRgba(rgb, srgb.W);
        }

        public static ColorRgba FromSrgb(float r, float g, float b, float a = 1)
        {
            return FromSrgb(new Vector3(r, g, b), a);
        }

        public static bool TryParse(ReadOnlySpan<char> colorText, out ColorRgba result)
        {
            ReadOnlySpan<char> span = colorText.Trim();
            if (span.Length < 2 || span[0] != '#')
            {
                result = default;
                return false;
            }

            ReadOnlySpan<char> hex = span[1..];
            if (hex.Length == 3 || hex.Length == 6)
            {
                if (ColorRgb.TryParse(span, out ColorRgb rgb))
                {
                    result = new ColorRgba(rgb, 1);
                    return true;
                }
            }
            else if (hex.Length == 4)
            {
                if (ColorRgb.TryParseHexNibble(hex[0], out int r)
                    && ColorRgb.TryParseHexNibble(hex[1], out int g)
                    && ColorRgb.TryParseHexNibble(hex[2], out int b)
                    && ColorRgb.TryParseHexNibble(hex[3], out int a))
                {
                    result = FromSrgb(new Vector3(r, g, b) / 15, a / 15f);
                    return true;
                }
            }
            else if (hex.Length == 8)
            {
                if (byte.TryParse(hex[0..2], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out byte r)
                    && byte.TryParse(hex[2..4], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out byte g)
                    && byte.TryParse(hex[4..6], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out byte b)
                    && byte.TryParse(hex[6..8], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out byte a))
                {
                    result = FromSrgb(new Vector3(r, g, b) / 255, a / 255f);
                    return true;
                }
            }

            result = default;
            return false;
        }

        public static bool TryParse(string? colorText, out ColorRgba result)
        {
            if (colorText is null)
            {
                result = default;
                return false;
            }
            return TryParse(colorText.AsSpan(), out result);
        }

        public static ColorRgba Parse(ReadOnlySpan<char> colorText)
        {
            if (!TryParse(colorText, out ColorRgba result))
            {
                throw new ArgumentException($"カラーコード '{colorText}' は無効です。", nameof(colorText));
            }
            return result;
        }

        public static ColorRgba Parse(string colorText)
        {
            return Parse(colorText.AsSpan());
        }

        public string ToHexString()
        {
            Vector4 srgb = Vector4.Clamp(Srgb, Vector4.Zero, Vector4.One);
            byte r = (byte)float.Round(srgb.X * 255);
            byte g = (byte)float.Round(srgb.Y * 255);
            byte b = (byte)float.Round(srgb.Z * 255);
            byte a = (byte)float.Round(srgb.W * 255);
            return a == 255 ? $"#{r:X2}{g:X2}{b:X2}" : $"#{r:X2}{g:X2}{b:X2}{a:X2}";
        }

        public static ColorRgba operator *(ColorRgba left, ColorRgba right) => new(left.Color * right.Color, left.Alpha * right.Alpha);
    }
}
