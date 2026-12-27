# EarTrumpet Channels

An app can sound quiet at 100% because Windows stores a separate gain for each audio channel. This fork of [EarTrumpet](https://github.com/File-New-Project/EarTrumpet) adds channel sliders and live peak meters to the tray flyout. You can adjust one app, restore every app on an output device, or balance the speakers themselves.

[Windows installer](https://github.com/NekoCoaster/EarTrumpet/releases/download/v2.3.1/EarTrumpet-Channels-2.3.1-Setup.exe) · [Portable ZIP](https://github.com/NekoCoaster/EarTrumpet/releases/download/v2.3.1/EarTrumpet-Channels-2.3.1-win-x86.zip) · [Changelog](CHANGELOG.md) · [Build and test](CHANNELS.md)

## Find a quiet app

In this example, VRChat is at 100% and the headphones are at 72%. The blue dot beside VRChat tells you that at least one channel is below 100%. Open the arrow to see both channels at 12.6%.

| Find the blue dot | Check the channel gains | After reset |
| --- | --- | --- |
| ![Collapsed mixer with a blue dot beside VRChat and Expand All available](Graphics/channels-collapsed.png) | ![VRChat expanded with left and right at 12.6% and short white peak meters](Graphics/channels-stereo.png) | ![Both VRChat channels restored to 100% with higher peaks, no dot and unchanged main sliders](Graphics/channels-reset.png) |

These screenshots show the Windows controls with simulated audio levels. The white bars show signal peaks. The percentages show channel gain.

**Lower your listening volume before resetting channels or equalizing speakers.** Playback can get much louder.

- **Reset to 100%** restores the channels for one app.
- **Reset App Channels** restores every app on the selected output device, including collapsed rows. App volume sliders, mute settings and speaker balance stay unchanged.
- **Sync L/R** or **Sync all** links future slider changes. Enabling it leaves the current values in place.

An asterisk beside a percentage means the app has multiple audio sessions with different gains for that channel. The slider shows the lowest gain. Moving it changes that channel in every matching session.

## Navigate the mixer

**Expand All** opens every available channel section in the window. As soon as one section opens, the button changes to **Collapse All**. Closing the flyout for one minute collapses all sections. Reopen it sooner to keep your place.

Arrows appear when Windows exposes more than one adjustable channel. An app may have multiple channels even if the device offers only one volume control.

## Balance speakers

On a device row, a blue dot means the speakers have unequal levels. In this 5.1 example, the front pair is at 72% and the subwoofer is at 48%. **Sync all** is off so you can adjust the subwoofer independently. **Equalize** raises each quieter speaker to match the loudest one. Windows may link the device volume to individual speaker levels.

<img src="Graphics/channels-51.png" width="360" alt="Six independent speaker sliders with Sync all off, Equalize available and a blue dot on the device row">

EarTrumpet reads the Windows speaker mask to label front, side, rear and height channels. It checks the physical speaker configuration if the output format lacks a usable mask. Apps with the same channel count inherit the device labels, though an app can use a different channel order.

Without a matching mask, two, six and eight channels use conventional stereo, 5.1 and 7.1 labels. Other layouts use numbered channels. Physical surround mapping still needs verification.

## Install or update

Exit any running copy of EarTrumpet, including the Microsoft Store version. Both downloads contain the same unsigned x86 app and require .NET Framework 4.8.

- **Windows installer** installs for your Windows account, adds a Start menu shortcut and enables startup at sign-in by default. Clear **Start with Windows** during setup to opt out. Run the next installer to update, or remove the app from Windows Settings under **Apps**.
- **Portable ZIP** starts with automatic startup off. Extract the entire ZIP to a folder you want to keep and run `EarTrumpet.exe`. To update, exit the app and extract the new ZIP into the same folder.

To change startup later, right-click the tray icon and open **Settings → General → Startup → Start with Windows**. This controls a shortcut in your Windows Startup folder. If you move the portable folder, run the app once from its new location to repair the shortcut. Before deleting a portable copy, clear the checkbox.

If you created a separate startup shortcut for an earlier version, remove that shortcut to avoid launching two copies.

## Credits

Based on [EarTrumpet by File-New-Project](README.upstream.md). See the [license](LICENSE) for the original terms and exclusions.
