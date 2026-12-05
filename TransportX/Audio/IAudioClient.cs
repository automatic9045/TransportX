using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
﻿namespace TransportX.Audio
{
    public interface IAudioClient
    {
        AudioListener Listener { get; }
    }
}
