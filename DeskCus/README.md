# DeskCus

DeskCus is a small native Windows desktop app for personalizing common settings without administrator access.

## Features

- Switch the current Windows account between light and dark themes.
- Choose a desktop wallpaper.
- Set Windows 11 taskbar icon alignment to left or centered.
- Choose and enable an accent color for the taskbar and Start menu (Windows version and theme dependent).
- Show or hide desktop icons.
- Switch between the default system sound scheme and no system sounds.
- Add a click-through cat that uses the supplied pixel-art walk, run, and sit frames, follows the pointer, and switches to the supplied raised-paw grooming pose after three idle seconds. The grooming sprite keeps its fur and collar recolorable. Customize its color, size, speed, accessory, and meow volume, or disable synthesized meows.
- Add a character buddy from the supplied eight-pose sprite sheet. It follows the pointer, walks, runs, waves, rests, and turns around; it can also ride on the cat. The two character options can be enabled independently.
- Choose whether the character carries a decorative shotgun or the shotgun follows the pointer by itself. Left-click triggers a brief muzzle flash and, if enabled, the supplied sound. Adjust its volume or turn the sound off; there are no bullets or hit effects.
- Save, apply, and delete local customization profiles, including cat and character companion settings.
- Choose whether DeskCus launches automatically when you sign in to Windows.
- Open the related Windows Settings pages for further options.

Changes are limited to the current Windows user. DeskCus does not download themes, install drivers, modify system files, or restart Explorer. Windows may require signing out or refreshing Explorer for taskbar changes. Windows 11 may require dark mode to display the accent color on the taskbar.

Profiles are stored in `%AppData%\DeskCus\profiles.xml`; cat and character companion preferences are saved in `%AppData%\DeskCus\cat.xml`. The shotgun MP3 remains a separate local file at `Assets\1213.mp3` beside the executable rather than being embedded in it. Existing profiles created by earlier versions remain compatible.

## Build

On Windows with the .NET Framework C# compiler installed, run:

```powershell
.\build.cmd
```

This embeds the cat sprite masks, character pose atlas, and decorative shotgun artwork into one executable, `DeskCus.exe`, next to the source file. Run it to start the app. The cat can be enabled or disabled and customized from the Cat buddy tab; character following, riding, and shotgun mode are controlled from the Buddies tab. In a shotgun mode, left-click plays a brief muzzle flash and the optional MP3 sound. Synthesized meows can be turned off or adjusted with the volume slider. Preferences persist between runs. The companions run only while DeskCus is open, and closing the app dismisses them. Use the Startup tab to add or remove DeskCus from your Windows sign-in startup.
