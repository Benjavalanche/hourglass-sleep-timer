<div align="center">

# ⏳ Hourglass Sleep Timer

**A sleep timer for Windows that goes as long as you need, and looks good doing it.**

![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0067C0)
![Version](https://img.shields.io/badge/version-5.3-F2A541)
![One file](https://img.shields.io/badge/one%20file-no%20dependencies-3DDCA3)
![No internet](https://img.shields.io/badge/internet%20access-none-7C5CFF)

<img src="docs/hero.webp" width="391" alt="The timer cycling through its themes: hourglass, Windows 95, cartoon TNT, Windows XP and more">

### [⬇️ Download SleepTimer.exe](https://github.com/Benjavalanche/hourglass-sleep-timer/releases/latest/download/SleepTimer.exe)

</div>

## Why it exists

<img src="docs/windows-options.png" width="400" align="right" alt="The Windows sleep menu, which jumps from 5 hours to Never">

I found the sleep options on my PC sorely lacking. The list stops at 5 hours, and the next choice is **Never**. I wanted something like 8 hours.

I also stream Steam games from my gaming PC to other screens, so it needs to stay awake during a game and still go to sleep afterwards.

So I used [Claude](https://claude.com) to develop the app I actually wanted: robust, full of features, and nice to look at.

**— [Benjavalanche](https://github.com/Benjavalanche)**

<br clear="right">

## It knows when you're still streaming

When a PC streams a game or video to another screen, it uploads steadily. The timer can watch for that, and only finish once the upload has stayed low for a while. It works with Steam and anything else that streams.

<img src="docs/stream.webp" alt="Timer settings: wait while this PC is streaming, over 3 Mbps, until it has been under that for 5 minutes">

You choose how much upload counts as streaming and how long it has to stay quiet. The page shows your current upload, so it's easy to pick a number.

## It tells you how the night went

When you're back, a notification says what happened after the timer put the PC to sleep:

> **Slept from 12:32 AM to 8:02 AM**<br>
> Waited 40m for streaming to stop.<br>
> Woken by the power button.

If something woke the PC in the night, or it never went to sleep at all, you'll see that too.

## Pick a window style

The whole program changes, not just the picture. The Windows styles bring back their title bars, menus, buttons, check boxes and progress bars.

<img src="docs/windows.webp" alt="The timer styled as Windows 3.1, 95, XP, Vista, 7, 10 and 11">

<details>
<summary><b>See the settings in Windows 95 style</b></summary>
<br>
<img src="docs/set95.webp" alt="Settings with gray raised buttons, square check boxes and a blue title bar">
</details>

It starts out in Midnight, set for 8 hours. There are twelve styles like it, from desert dusk to a living spaceship, each with its own timepiece:

<img src="docs/timepieces.webp" alt="Twelve themes, with hourglasses, a sundial, a candle, an alarm clock, TNT, orbs, liquid metal and a living ship">

Windows 10 and 11 styles use your PC's own light or dark mode and accent color, so the timer sits right in with everything else.

## Then pick a timepiece

Every timepiece works with every window style. Windows 95 with a candle? Go ahead.

<img src="docs/mix.webp" alt="Four mixes: Windows 95 with a candle, Midnight with TNT, Windows XP with an hourglass, and Windows 11 with liquid metal">

<img src="docs/toasters.webp" width="300" align="right" alt="Winged toasters and slices of toast flying across a Windows 3.1 window">

**And yes, there are flying toasters.** Pick them as a timepiece and the toast browns as time runs out. Or start the Windows 3.1 clock, leave your PC alone for a minute, and see what shows up.

<br clear="right">

## Or make your own

Themes are plain text files with a note beside every setting. Change a color, save, click the timer, and there it is. You can even use your own picture as the timepiece.

<img src="docs/custom.webp" alt="Three custom themes: a campfire, a blueprint and bubblegum">

**[Read the theme guide](docs/THEMES.md)**

## Everything it does

| | |
| --- | --- |
| ⏱️ **Any length** | From one second to ten years. Set your own quick buttons, or count down to a time of day |
| 💤 **Eight endings** | Sleep, hibernate, shut down, restart, lock, screen off, just alert, or open a file |
| 🎮 **Patient** | Waits for streaming, downloads and heavy work, or until you've stepped away from the mouse, keyboard and game controllers. You can limit how long |
| 🌙 **Bedtime** | Starts itself every night, on the days you pick, with a different time on Friday and Saturday. Skip a night with one click |
| 🎨 **Yours** | 20 window styles, 21 timepieces, and as many of your own as you like |
| 🔔 **Alerts your way** | Window, Windows notification, banner, taskbar flash or screen glow, with eleven built-in sounds or your own |
| 🔉 **Gentle** | Can fade the volume out over the last minute, and puts it back when you return |
| 📐 **Any size** | Drag an edge and everything scales. Wide windows put the timepiece beside the controls, and it never shrinks too small to read |
| 📌 **Out of the way** | Time left in the notification area, a floating mini timer, a thin edge bar, and docking to any corner |
| ⌨️ **Hotkeys** | Five you can set yourself, working from any app |
| 🔗 **Shortcuts** | Start, add time, pause or cancel from a desktop shortcut, a Stream Deck button or a script |
| ↩️ **Forgiving** | Return any page to its defaults, undo that, or save every setting to a file |
| 🪶 **Light** | Around 5% of one processor core while visible, and it stops drawing when hidden |

<img src="docs/wide.webp" alt="The timer in a wide window, with the living ship beside the controls">

<details>
<summary><b>See the theme picker and settings</b></summary>
<br>
<img src="docs/settings.webp" alt="Settings open beside the timer, showing the window styles">
</details>

## Get it running

1. [Download SleepTimer.exe](https://github.com/Benjavalanche/hourglass-sleep-timer/releases/latest/download/SleepTimer.exe). It works on Windows 10 and 11, with nothing else to install.
2. Open it. To add it to your Start menu or start it with Windows, go to **Settings > Install**.

> [!NOTE]
> Windows may say it doesn't recognize the app, because it isn't signed with a paid certificate. Choose **More info > Run anyway** if you're happy to, or build it yourself.

**To build it yourself,** select **Code > Download ZIP** above, extract it, and double-click `build.cmd`. It uses the compiler that comes with Windows.

> [!TIP]
> Set Windows' own sleep option to **Never**, so the timer is the only thing deciding when the PC sleeps.

**To remove it,** choose **Settings > Install > Uninstall**, or use Windows Settings > Apps. That also removes autostart, your settings and history. Themes you made are kept.

<details>
<summary><b>Shortcuts and the command line</b></summary>

Put any of these after `SleepTimer.exe` in a desktop shortcut's **Target** box, a Stream Deck button or a script. If the timer is already open, the command goes to that one.

| Option | What it does |
| --- | --- |
| `/start 8h` | Start a countdown, replacing any that's running. Without a time, it uses the one set in the timer |
| `/at 11:30 PM` | Count down to a time of day |
| `/do sleep` | Used with `/start` or `/at`, picks what happens at the end: `sleep`, `hibernate`, `shutdown`, `restart`, `lock`, `screenoff`, `alert` or `open`. It stays picked afterwards |
| `/add 30m` | Add time |
| `/pause` | Pause or resume |
| `/cancel` | Cancel the countdown |
| `/show` | Bring the window forward too |
| `/tray` | Start hidden in the notification area |
| `/quiet` | No messages. The exit code is 0 if it worked and 1 if it didn't |
| `/help` | Show this list |
| `/install`, `/uninstall` | Install or remove for the current user |
| `/test [seconds]` | Dry run: never sleeps, saves settings or installs |

</details>

## Privacy

The app never connects to the internet. To notice streaming, it reads how much data the PC has sent, never what's in it. To tell you how the night went, it reads the sleep and wake times Windows keeps in its own log. Settings, history and themes stay in `%APPDATA%\HourglassSleepTimer`.

## Credits

**Idea and direction:** [Benjavalanche](https://github.com/Benjavalanche)<br>
**Design and code:** Claude Opus 5.6, by Anthropic

See the [changelog](CHANGELOG.md) for what's new in each version.

<sub>The Windows styles and flying toasters are drawn from scratch as a tribute to their eras. Windows is a trademark of Microsoft and Steam is a trademark of Valve. This project isn't affiliated with or endorsed by either.</sub>
