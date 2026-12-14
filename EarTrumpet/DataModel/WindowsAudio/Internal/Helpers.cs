using EarTrumpet.Extensions;
using EarTrumpet.Interop;
using EarTrumpet.Interop.MMDeviceAPI;
using System;

namespace EarTrumpet.DataModel.WindowsAudio.Internal
{
    internal interface IChannelPeak
    {
        float Peak { get; }
    }

    internal static class Helpers
    {
        // Reuse each meter's buffer. No unmanaged allocation per sample.
        public static void ReadPeakValues(IAudioMeterInformation meter, ref float[] buffer)
        {
            try
            {
                uint count = meter.GetMeteringChannelCount();
                if (buffer.Length != count) buffer = new float[count];
                if (count > 0 && meter.GetChannelsPeakValues(count, buffer) == HRESULT.S_OK) return;
            }
            catch (Exception ex) when (ex.Is(HRESULT.AUDCLNT_E_DEVICE_INVALIDATED))
            {
                // Clear stale levels when the output is disconnected.
            }
            Array.Clear(buffer, 0, buffer.Length);
        }
    }
}
