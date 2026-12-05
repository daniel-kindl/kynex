# Brand asset evidence

This record gives the evidence for issue #24, "Add Kynex brand assets". It covers AC-065 of the Kynex v0.6 specification in issue #5. The specification does not approve any brand asset. The assets here are proposals for the owner to review.

- Date: 2026-12-05.
- Branch: `feat/24-brand-assets`.
- Run by: the agent on the owner's workstation. No device was used.

## Summary

| Item | Result |
| --- | --- |
| Logo, launcher and notification assets are separate source files | PASS |
| Adaptive icon has a background, a foreground and a monochrome layer | PASS |
| Foreground and monochrome layer stay inside the 66 dp safe zone | PASS |
| Notification icon has one color | PASS |
| Small-size legibility at 24 px and 48 px, from a Skia render | PASS |
| Android host build with `-warnaserror` and its format check | PASS |
| Owner review of the logo, the launcher icon and the notification icon | NOT RUN |
| Launcher render on a device, with the themed icon | NOT RUN |
| Notification render on a device | NOT RUN |

The owner review is NOT RUN, because the owner was not available. Each asset has its own review section below, so that the owner can accept or reject each one alone.

## Source files

| Asset | File |
| --- | --- |
| Logo | [assets/brand/kynex-logo.svg](../../assets/brand/kynex-logo.svg) |
| Launcher background | `src/Kynex.Android/Resources/drawable/ic_launcher_background.xml` |
| Launcher foreground | `src/Kynex.Android/Resources/drawable/ic_launcher_foreground.xml` |
| Launcher monochrome layer | `src/Kynex.Android/Resources/drawable/ic_launcher_monochrome.xml` |
| Adaptive icon | `src/Kynex.Android/Resources/mipmap-anydpi/ic_launcher.xml` and `ic_launcher_round.xml` |
| Notification icon | `src/Kynex.Android/Resources/drawable/ic_stat_kynex.xml` |
| Colors | `src/Kynex.Android/Resources/values/colors.xml` |

The manifest sets `android:icon` and `android:roundIcon`. The recording notification and the smoke notification use `ic_stat_kynex` in place of the generic Bluetooth system icon.

## Checks that run with no device

`tests/Kynex.App.Tests/Brand` holds the checks. They read the vector XML and the SVG, and they render the shapes with SkiaSharp. CI runs them with the other tests.

| Check | Test class |
| --- | --- |
| The logo is an SVG under source control, with a canvas tile, two blue arms and a neutral stem | `LogoTests` |
| The logo has the same path data as the launcher background and foreground, in the same order | `LogoTests` |
| The logo has an opaque dark tile, so that it reads on a light page | `LogoTests` |
| The adaptive icon names a background, a foreground and a monochrome layer, for `ic_launcher` and `ic_launcher_round` | `LauncherIconTests` |
| Each layer has a 108 unit viewport. The manifest names the icons. | `LauncherIconTests` |
| Each point of the foreground and of the monochrome layer is at most 33 units from the center | `LauncherIconTests` |
| The monochrome layer has one opaque color and the shapes of the foreground | `LauncherIconTests` |
| The background is one opaque `color.canvas` square over the whole grid | `LauncherIconTests` |
| The foreground uses `color.text-primary` and `color.action`, with at least 3:1 contrast on the background | `LauncherIconTests` |
| The K stays readable at 48, 96 and 432 px under a circular mask | `LauncherIconTests` |
| The K is the same above and below its axis | `LauncherIconTests`, `NotificationIconTests` |
| Each arm starts inside the stem, and the stem is drawn last. The column just right of the stem has one run of ink. A mutation that moves the arm starts to the old shape, outside the stem, fails both checks. | `LauncherIconTests` |
| The notification icon has a 24 unit viewport, one opaque color and one unit of padding | `NotificationIconTests` |
| At 24 px and 48 px, the stem and the arms are solid and the gaps are empty | `NotificationIconTests` |
| The stem edges fall on whole pixels at 24 px, so no grey column shows | `NotificationIconTests` |
| At 24 px, the stem is at least 3 px wide and the ink covers 20% to 50% of the icon | `NotificationIconTests` |
| The recording notifications use `ic_stat_kynex` and no system icon | `NotificationIconTests` |

The tests use SkiaSharp 3.119.4, which the test project now references directly and pins in `Directory.Packages.props`. The path data uses only absolute `M`, `L`, `H`, `V` and `Z` commands, so that the checks read each point.

### Contrast

Measured on `color.canvas` (`#0B0D11`) with the WCAG 2.2 formula:

| Color | Ratio |
| --- | --- |
| `color.action` `#6FA8FF` | 8.08:1 |
| `color.text-primary` `#F2F5F8` | 17.77:1 |
| White, the notification icon | 19.45:1 |

## Logo review

The logo is an angular K on a dark `color.canvas` tile. A neutral stem carries the counterstroke. Two blue arms carry the primary stroke. The tile makes the logo readable on a light page, because the stem is almost white. The K is 46 of 108 units high. The silhouette is original and the specification does not lock it. It has no gradient, no glass and no 3D effect (brand personality). The wordmark is not part of this asset, because the font is not decided.

![The Kynex logo on its dark tile, 512 px](brand-assets/logo-512.png)

| Review item | Result |
| --- | --- |
| Original design, not the mockup provisional icon | PASS, by the agent |
| One blue accent and neutral surfaces (C-018) | PASS, by the agent |
| Owner acceptance | NOT RUN |

## Launcher icon review

The background is solid `color.canvas`. The foreground is the logo. The monochrome layer has the same shape in one color, for the themed icon of Android 13 and later. The 432 px render shows the full 108 dp grid under a circular mask. The 48 px render is enlarged 8 times. The K is 46 of 108 units high, about 70% of the 66 dp safe zone. The monochrome render shows the white ink on the dark tile, so that a reviewer sees it. Android tints the layer itself.

![The launcher icon under a circular mask](brand-assets/launcher-432.png)

![The launcher icon at 48 px, enlarged 8 times](brand-assets/launcher-48-x8.png)

![The monochrome layer at 48 px, enlarged 8 times](brand-assets/launcher-monochrome-48-x8.png)

| Review item | Result |
| --- | --- |
| Foreground inside the safe zone, so that no mask cuts it | PASS |
| Foreground and background contrast at least 3:1 | PASS |
| K readable at 48 px, with open notches above and below the arms | PASS, by the agent |
| Monochrome layer keeps the gaps | PASS |
| Render on a device with a launcher mask and the themed icon | NOT RUN |
| Owner acceptance | NOT RUN |

The device render is NOT RUN. No Android 16 device is available, and the Pixel 9a is not used for this work. The Samsung phone runs Android 15, and the app needs API 36, so it cannot install the app.

## Notification icon review

The notification icon is a heavier K on a 24 dp grid. It does not reuse the launcher paths. The stem is on whole pixels (x 5 to 9). Android reads only the alpha of a small icon, so the icon is white. The render shows the icon on `color.canvas`. Each square is one pixel at 24 px, enlarged 16 times.

![The notification icon at 24 px, enlarged 16 times](brand-assets/notification-24-x16.png)

![The notification icon at 48 px](brand-assets/notification-48.png)

| Review item | Result |
| --- | --- |
| One color, with alpha shape only | PASS |
| Stem 4.5 px wide and arms with open gaps at 24 px | PASS |
| Readable at 24 px and 48 px | PASS, by the agent |
| Render in the status bar and the notification shade of a device | NOT RUN |
| Owner acceptance | NOT RUN |

The device render is NOT RUN for the same reason as the launcher render.

## Reproduce

Run `dotnet test --project tests/Kynex.App.Tests --configuration Release --filter-namespace "Kynex.App.Tests.Brand"`. The tests write the renders to `tests/Kynex.App.Tests/bin/Release/net11.0/captures/brand`. This record keeps a copy of the renders under `docs/evidence/brand-assets`.
