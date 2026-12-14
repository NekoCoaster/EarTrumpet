# EarTrumpet Channels

An app can sound quiet even when its volume slider reads 100%. Windows also stores a separate gain for each audio channel. This fork of [EarTrumpet](https://github.com/File-New-Project/EarTrumpet) puts those controls and live peak meters in the tray flyout.

[Download the Windows release candidate](https://github.com/NekoCoaster/EarTrumpet/releases/tag/v2.3.0-channels.1) · [Build and test](CHANNELS.md)

| Stereo | 5.1 surround |
| --- | --- |
| ![VRChat at 100% with both channels at 12.6%](Graphics/channels-stereo.png) | ![Six independent channel levels with separate peak meters and Sync all turned off](Graphics/channels-51.png) |

The screenshots use the WPF controls with sample levels. In the stereo example, both channels are at 12.6% even though the app slider is at 100%.

## Getting started

Exit any running copy of EarTrumpet, extract the entire ZIP and run `EarTrumpet.exe`. This unsigned build requires .NET Framework 4.8. It does not receive Microsoft Store updates.

Open EarTrumpet from the system tray and click the arrow beside an app or output device. The arrow appears when Windows exposes more than one adjustable channel.

- **Blue dot** means at least one app channel is below 100%, or the device channels have different levels.
- **Sync L/R** or **Sync all** links subsequent slider changes. Turning it on leaves the current levels intact.
- **Reset to 100%** restores all app channels without moving the main app slider.
- **Equalize** raises quieter device channels to match the loudest one. Windows may link device channels to the master volume.

**Turn down your headphones before using Reset or Equalize.** Either action can make playback much louder.

If an app has multiple audio sessions, an asterisk marks channels whose levels differ across sessions. The slider shows the lowest gain and applies edits to all matching sessions.

## Surround sound

Six and eight channels use common 5.1 and 7.1 speaker layouts. Labels follow channel count, so check the mapping if your driver uses a different speaker order. Other layouts above stereo use numbered channels. The surround controls have been tested with simulated sessions. Physical surround mapping remains unverified.

## Credits

Based on [EarTrumpet by File-New-Project](README.upstream.md). See the [license](LICENSE) for the original terms and exclusions.
