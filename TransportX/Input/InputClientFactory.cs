using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Diagnostics;
using TransportX.Input.Configuration;

namespace TransportX.Input
{
    internal static class InputClientFactory
    {
        public static InputClient Create(InputHost host, Data.InputConfig config, IErrorCollector errorCollector)
        {
            HashSet<Guid> controllerGuids = [];
            Dictionary<string, InputProfile.GameControllerData> controllersData = [];
            foreach (Data.GameControllerReference controllerRef in config.GameControllers)
            {
                string path = Path.Combine(Data.Config.BaseDirectory, controllerRef.Path);
                Data.Input.GameControllers.GameController data = Data.Input.GameControllers.GameController.Import(path, errorCollector);

                controllerGuids.Add(controllerRef.DeviceGuid);
                controllersData.Add(controllerRef.Key, new InputProfile.GameControllerData(controllerRef.DeviceGuid, data));
            }

            Dictionary<string, InputProfile> profiles = [];
            foreach (Data.InputProfileReference profileRef in config.Profiles)
            {
                string path = Path.Combine(Data.Config.BaseDirectory, profileRef.Path);
                Data.Input.InputProfile data = Data.Input.InputProfile.Import(path, errorCollector);

                IErrorCollector profileErrorCollector = IErrorCollector.Default();
                profileErrorCollector.Reported += (sender, e) =>
                {
                    Error error = e.Error.ChangeSource(path);
                    errorCollector.Report(error);
                };

                InputProfile profile = InputProfile.FromData(profileRef.Key, data, controllersData, profileErrorCollector);
                profiles.Add(profile.Key, profile);
            }

            MessageBox.Button okButton = new("OK", SDL.MessageBoxButtonFlags.ReturnkeyDefault);
            MessageBox.Button guidButton = new("GUID をコピー", default);
            foreach ((Guid guid, JoystickInfo device) in host.JoystickDevices)
            {
                if (controllerGuids.Contains(guid)) continue;

                MessageBox.Show($"未登録のゲームコントローラーを認識しました:\n\n{device.Name}",
                    [okButton, guidButton], nameof(TransportX), SDL.MessageBoxFlags.Information, null, out MessageBox.Button? result);
                if (result != guidButton) continue;

                SDL.SetClipboardText(guid.ToString("D"));
            }

            return new InputClient(host, profiles);
        }
    }
}
