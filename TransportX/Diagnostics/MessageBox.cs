using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using SDL3;

namespace TransportX.Diagnostics
{
    public static class MessageBox
    {
        public static void Show(string message, string? title = null, SDL.MessageBoxFlags flags = default, IWindow? window = null)
        {
            nint pWindow = window?.Handle ?? nint.Zero;
            SDL.ShowSimpleMessageBox(flags, title ?? string.Empty, message, pWindow);
        }

        public static bool Show(string message, ReadOnlySpan<Button> buttons, string? title, SDL.MessageBoxFlags flags, IWindow? window,
            [MaybeNullWhen(false)] out Button result)
        {
            int buttonStride = Marshal.SizeOf<SDL.MessageBoxButtonData>();
            nint pButtons = buttons.Length == 0 ? nint.Zero : Marshal.AllocHGlobal(buttonStride * buttons.Length);

            try
            {
                for (int i = 0; i < buttons.Length; i++)
                {
                    Button button = buttons[i];
                    SDL.MessageBoxButtonData buttonData = new()
                    {
                        Flags = button.Flags,
                        ButtonID = i + 1,
                        Text = button.Text,
                    };
                    Marshal.StructureToPtr(buttonData, pButtons + i * buttonStride, false);
                }

                SDL.MessageBoxData data = new()
                {
                    Flags = flags,
                    Window = window?.Handle ?? nint.Zero,
                    Title = title ?? string.Empty,
                    Message = message,
                    NumButtons = buttons.Length,
                    Buttons = pButtons,
                };

                SDL.ShowMessageBox(in data, out int buttonId);

                if (0 < buttonId && buttonId <= buttons.Length)
                {
                    result = buttons[buttonId - 1];
                    return true;
                }
                else
                {
                    result = default;
                    return false;
                }
            }
            finally
            {
                if (pButtons != nint.Zero)
                {
                    for (int i = 0; i < buttons.Length; i++)
                    {
                        Marshal.DestroyStructure<SDL.MessageBoxButtonData>(pButtons + i * buttonStride);
                    }
                    Marshal.FreeHGlobal(pButtons);
                }
            }
        }


        public class Button
        {
            public string Text { get; }
            public SDL.MessageBoxButtonFlags Flags { get; }

            public Button(string text, SDL.MessageBoxButtonFlags flags)
            {
                Text = text;
                Flags = flags;
            }
        }
    }
}
