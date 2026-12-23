# Make your own theme

A theme is a small text file. You can change every color, the font, the shapes, the wording and the sound, and use your own picture as the timepiece.

<img src="custom.webp" alt="Three custom themes: Custom, Blueprint and Bubblegum">

*Left to right: the built-in Custom example, [Blueprint](../themes/Blueprint.theme) and [Bubblegum](../themes/Bubblegum.theme).*

## Make one

1. Open **Settings > Themes** and select **Create a theme**. The timer switches to your new theme, and its file opens in Notepad with a note beside every setting.
2. Change something after an equals sign, then save.
3. Click the timer window. It updates straight away.

If a line can't be used, the Themes page tells you which one. The rest of the theme still works.

## Use someone else's

1. Open **Settings > Themes** and select **Open the themes folder**.
2. Put the `.theme` file in it, along with its picture if it has one.
3. Click the timer window, then pick the theme from the list.

Theme files only hold settings. They can't run anything.

## Use your own picture

Put a PNG or JPG in the themes folder, then name it in your theme file:

```ini
timepiece = moon.png
```

The picture dims from the top as time runs out. A PNG with a transparent background, a little taller than it is wide, looks best.

## All the settings

You can leave out any line. Colors are `#RRGGBB`, or `#AARRGGBB` to make them see-through, where `AA` runs from `00` (invisible) to `FF` (solid).

| Setting | What it changes |
| --- | --- |
| `name` | The name in the list |
| `top`, `bottom` | Window background, blending from one to the other |
| `text` | Main text |
| `accent`, `accent 2` | Highlights, the progress line and the start button |
| `buttons`, `lines` | Button color, and the thin lines around things |
| `boxes`, `box text` | Boxes you type in |
| `title bar`, `title text` | The strip along the top |
| `font` | Any font on the PC |
| `corners`, `button corners` | Roundness, from 0 to 40 |
| `border`, `border color` | Window border, from 0 to 6 thick |
| `style` | `flat`, `glossy` or `raised` |
| `timepiece` | `hourglass`, `sundial`, `candle`, `alarm clock`, `tnt`, `orbs`, `liquid metal`, `living ship`, `windows 3.1`, `windows 95`, `windows xp`, `windows vista`, `windows 7`, `windows 10`, `windows 11`, `flying toasters`, or a picture file |
| `sand`, `sand shade`, `frame`, `frame shade` | Timepiece colors |
| `start button`, `ready message` | Wording |
| `sound` | `glass bell`, `gong`, `church bell`, `alarm beeps`, `fuse and boom`, `space chord`, `metal drops`, `heartbeat`, `pc speaker`, `windows sound`, `startup chime` or `silent` |
