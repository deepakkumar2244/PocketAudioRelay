# Pocket Audio Relay

**By DUOD Studio** · Windows transmitter + Android receiver

Use your Android phone as the audio bridge from your Windows PC to your Bluetooth earbuds. **The PC does not need Bluetooth.**

[Download Windows + Android builds](https://github.com/deepakkumar2244/PocketAudioRelay/releases/latest)

![Diagram: Windows captures system audio, sends it over a private local network to Android, and Android plays it through Bluetooth earbuds](docs/audio-path.svg)

## Highlights

- **Windows audio, not the microphone:** WASAPI loopback captures the active default Windows playback device.
- **Local connection:** PC can use Ethernet while Android uses Wi-Fi on the same private router. No account or cloud relay.
- **Fresh pairing code:** the Windows app shows the private IPv4 address, port and code. One phone can listen at a time.
- **DUOD Studio branding:** both apps use a light theme with the black studio logo and a short startup fade. Look for **PocketAudioTraches** and the waveform icon on Android.

<p>
  <img src="docs/windows-demo.png" alt="Windows relay UI with an example IP and system-audio mode" width="540">
  <img src="docs/android-icon.svg" alt="PocketAudioTraches Android waveform icon" width="108">
</p>

## Quick start

1. On the phone, pair Bluetooth earbuds and make sure they are selected for **media audio**.
2. Put the PC and Android phone on the **same trusted private network**. Avoid guest Wi-Fi and VPN adapters. A hotspot works only if it allows the phone to reach the PC.
3. Unzip the Windows download and start **PocketAudioRelay.exe**. Pick the PC's local IPv4 address. Keep **Test tone only** unchecked, then click **Start sharing**. If Windows asks about firewall access, allow **Private networks** only.
4. Install **PocketAudioTraches.apk** on Android 8 or later. Install only from a source you trust; turn off “Allow from this source” afterward if Android asked you to enable it. This is a sideload build, not a Play Store release.
5. In the Android app, enter the IP, port (**49825** by default), and the **12-character pairing code** shown on the PC. Tap **Connect**, then play audio on Windows.
6. Tap **Disconnect** on Android or click **Stop** on Windows when finished.

> [!WARNING]
> The pairing code limits connections but does **not** encrypt the audio. Use only on a trusted private LAN. Do not forward port 49825 or disable your firewall.

## How it works

Windows captures playback through the active default render device and converts it to 16-bit PCM. The receiver connects over TCP and sends the pairing code. After accepting it, Windows sends the PCM format and audio stream; Android plays it using its selected media output. Bluetooth routing is handled by Android, not by Windows or this app.

## Troubleshooting

| Problem | Check |
| --- | --- |
| Repeating beep instead of PC sound | Stop sharing, uncheck **Test tone only**, then start and reconnect with the new code. |
| Phone cannot connect | Recheck the IP and current code. Confirm both devices share the same subnet and Windows allows private-network access. |
| Connected but silent | Check **Windows Settings → System → Sound**. The PC needs an active playback device, even if it is an HDMI device with no audible speakers. Check Android's media volume and Bluetooth output. |
| Noticeable delay | Wi-Fi and Bluetooth both add latency. The relay is for listening, not zero-latency gaming. Protected audio may not be capturable. |
| Android refuses an update | An in-place update requires the same package and signer. Don't uninstall until you've checked whether you need the old app's settings. |

## Build from source

**Windows:** run the PowerShell build script from the repository root. It uses the Windows .NET Framework C# compiler and downloads the pinned NAudio dependency from NuGet. Output: `Windows/dist/PocketAudioRelay.exe`. The executable embeds NAudio; see the accompanying [NAudio license](Windows/NAudio-LICENSE.txt). The distributed EXE is unsigned.

```powershell
.\Windows\build.ps1
```

**Android:** open `Android/` as a project in Android Studio with JDK 17 and Android SDK 36. Build an APK using **Build → Generate App Bundles or APKs → Generate APKs**. Locally built and downloadable APKs can have different signatures. No signing key is included in this repository.

**Verification:** the Windows self-test checks the tone path, real WASAPI loopback and rejection of an incorrect pairing code. The Android release APK's manifest and signature were verified. End-to-end Bluetooth playback on a physical phone was not re-tested for this release.
