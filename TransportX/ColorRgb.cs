using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace TransportX
{
    public readonly record struct ColorRgb(Vector3 Linear)
    {
        private const float Power = 1 / 2.2f;

        public static readonly ColorRgb Black = new(Vector3.Zero);
        public static readonly ColorRgb White = new(Vector3.One);


        public Vector3 Srgb
        {
            get
            {
                Vector3 linear = Vector3.Max(Vector3.Zero, Linear);
                return new Vector3(float.Pow(linear.X, Power), float.Pow(linear.Y, Power), float.Pow(linear.Z, Power));
            }
        }

        public static ColorRgb FromSrgb(Vector3 srgb)
        {
            srgb = Vector3.Max(Vector3.Zero, srgb);
            Vector3 linear = new(float.Pow(srgb.X, 2.2f), float.Pow(srgb.Y, 2.2f), float.Pow(srgb.Z, 2.2f));
            return new ColorRgb(linear);
        }

        public static ColorRgb FromSrgb(float r, float g, float b)
        {
            return FromSrgb(new Vector3(r, g, b));
        }

        public static bool TryParse(ReadOnlySpan<char> colorText, out ColorRgb result)
        {
            ReadOnlySpan<char> span = colorText.Trim();
            if (span.Length < 2 || span[0] != '#')
            {
                result = default;
                return false;
            }

            ReadOnlySpan<char> hex = span[1..];
            if (hex.Length == 3)
            {
                if (TryParseHexNibble(hex[0], out int r)
                    && TryParseHexNibble(hex[1], out int g)
                    && TryParseHexNibble(hex[2], out int b))
                {
                    result = FromSrgb(new Vector3(r, g, b) / 15);
                    return true;
                }
            }
            else if (hex.Length == 6)
            {
                if (byte.TryParse(hex[0..2], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out byte r)
                    && byte.TryParse(hex[2..4], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out byte g)
                    && byte.TryParse(hex[4..6], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out byte b))
                {
                    result = FromSrgb(new Vector3(r, g, b) / 255);
                    return true;
                }
            }

            result = default;
            return false;
        }

        public static bool TryParse(string? colorText, out ColorRgb result)
        {
            if (colorText is null)
            {
                result = default;
                return false;
            }
            return TryParse(colorText.AsSpan(), out result);
        }

        public static ColorRgb Parse(ReadOnlySpan<char> colorText)
        {
            if (!TryParse(colorText, out ColorRgb result))
            {
                throw new ArgumentException($"カラーコード '{colorText}' は無効です。", nameof(colorText));
            }
            return result;
        }

        public static ColorRgb Parse(string colorText)
        {
            return Parse(colorText.AsSpan());
        }

        public string ToHexString()
        {
            Vector3 srgb = Vector3.Clamp(Srgb, Vector3.Zero, Vector3.One);
            byte r = (byte)float.Round(srgb.X * 255);
            byte g = (byte)float.Round(srgb.Y * 255);
            byte b = (byte)float.Round(srgb.Z * 255);
            return $"#{r:X2}{g:X2}{b:X2}";
        }

        internal static bool TryParseHexNibble(char c, out int value)
        {
            if (c is >= '0' and <= '9')
            {
                value = c - '0';
                return true;
            }
            if (c is >= 'a' and <= 'f')
            {
                value = c - 'a' + 10;
                return true;
            }
            if (c is >= 'A' and <= 'F')
            {
                value = c - 'A' + 10;
                return true;
            }

            value = 0;
            return false;
        }

        public static ColorRgb operator +(ColorRgb left, ColorRgb right) => new(left.Linear + right.Linear);
        public static ColorRgb operator -(ColorRgb left, ColorRgb right) => new(left.Linear - right.Linear);
        public static ColorRgb operator *(ColorRgb left, ColorRgb right) => new(left.Linear * right.Linear);
        public static ColorRgb operator *(ColorRgb color, float scalar) => new(color.Linear * scalar);
        public static ColorRgb operator *(float scalar, ColorRgb color) => new(scalar * color.Linear);
        public static ColorRgb operator /(ColorRgb color, float scalar) => new(color.Linear / scalar);
    }
}
