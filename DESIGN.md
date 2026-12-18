---
name: Kynex
description: A local-first, dark-first Android workout logger.
# Colors. Each value comes from src/Kynex.App/Theme/Tokens.axaml.
colors:
  canvas: "#0B0D11"
  surface: "#171C22"
  surface-raised: "#252D36"
  surface-pressed: "#2F3945"
  border: "#475361"
  control-border: "#738093"
  # Text roles.
  text-primary: "#F2F5F8"
  text-secondary: "#AEB8C4"
  text-disabled: "#738093"
  # Action and status roles.
  action: "#6FA8FF"
  action-pressed: "#5A97F5"
  on-action: "#0B0D11"
  focus: "#6FA8FF"
  success: "#22C55E"
  warning: "#F59E0B"
  danger: "#EF4444"
  on-danger: "#0B0D11"
  # Heart rate zones: Signal Blue at five strengths on Slate Surface.
  zone-1: "#2C3E57"
  zone-2: "#3A547A"
  zone-3: "#4A6DA2"
  zone-4: "#5C89CE"
  zone-5: "#6FA8FF"
# Type roles. One px is one dp, and sizes follow the OS font scale.
typography:
  title:
    fontFamily: "Inter, sans-serif"
    fontSize: 28px
    fontWeight: 600
  heading:
    fontFamily: "Inter, sans-serif"
    fontSize: 20px
    fontWeight: 600
  # Body and label.
  body:
    fontFamily: "Inter, sans-serif"
    fontSize: 16px
    fontWeight: 400
  label:
    fontFamily: "Inter, sans-serif"
    fontSize: 14px
    fontWeight: 500
  # Metric readouts.
  metric:
    fontFamily: "Inter, sans-serif"
    fontSize: 36px
    fontWeight: 700
    fontFeature: "tnum"
# Shape and spacing.
rounded:
  control: 12px
spacing:
  space-1: 4px
  space-2: 8px
  space-3: 12px
  space-4: 16px
  space-6: 24px
  space-8: 32px
  space-12: 48px
# Components, part 1.
components:
  button-primary:
    backgroundColor: "{colors.action}"
    textColor: "{colors.on-action}"
    rounded: "{rounded.control}"
    height: 56px
  button-primary-pressed:
    backgroundColor: "{colors.action-pressed}"
    textColor: "{colors.on-action}"
  # Components, part 2.
  button-secondary:
    backgroundColor: "{colors.surface-raised}"
    textColor: "{colors.text-primary}"
    rounded: "{rounded.control}"
    padding: 8px 16px
    height: 48px
  button-danger:
    backgroundColor: "{colors.danger}"
    textColor: "{colors.on-danger}"
    rounded: "{rounded.control}"
  # Components, part 3.
  button-quiet:
    textColor: "{colors.text-secondary}"
    height: 48px
  stepper:
    backgroundColor: "{colors.surface-raised}"
    textColor: "{colors.text-primary}"
    rounded: "{rounded.control}"
    size: 56px
  # Components, part 4.
  text-field:
    backgroundColor: "{colors.surface-raised}"
    textColor: "{colors.text-primary}"
    rounded: "{rounded.control}"
    height: 48px
  list-row:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.text-primary}"
    rounded: "{rounded.control}"
    padding: 12px 16px
  # Components, part 5.
  navigation-bar:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.text-secondary}"
    height: 56px
  dialog:
    backgroundColor: "{colors.surface-raised}"
    rounded: "{rounded.control}"
    padding: 24px
---

# Design System: Kynex

This file records the design system that the code ships. The source is `src/Kynex.App/Theme`. When this file and the code differ, the code is correct, and this file must be updated.

## Overview

**Creative North Star: "The Training Log"**

Kynex looks like a plain, exact record that you keep between sets. The screens are dark, calm and structured. They show what was measured and nothing more. A gap or an unknown value stays visible as text, and it is never filled with a decorative number.

The system is a hybrid. Normal screens, such as History and Settings, have restrained data density with grouped rows on a dark canvas. Workout screens have large, full-width controls that you can touch with one hand. One blue accent marks the action and the selection. Status colors show status only.

The owner rejected gamification pressure, glass effects, neon gradients, decorative 3D and an excess of cards.

**Key Characteristics:**

- Dark first, with three tonal surface steps on a near-black canvas.
- One accent color for actions, selection and focus.
- Large touch targets: 48 dp for each control, 56 dp for primary workout actions.
- Tabular digits for each number that changes.
- Outline icons from Tabler Icons with a 2 dp stroke on a 24 dp grid.

## Colors

The palette is a cool near-black neutral scale with one soft blue accent and three status colors.

### Primary

- **Signal Blue** (action): the primary button, the selected navigation item, the checked toggle, the selected activity border and the text selection highlight.
- **Pressed Blue** (action-pressed): the pressed and checked-pressed state of the primary controls.
- **Focus Blue** (focus): the keyboard focus ring. It has the same value as Signal Blue.

### Neutral

- **Night Canvas** (canvas): the background of each screen. It is also the text color on Signal Blue and on Danger Red.
- **Slate Surface** (surface): list rows, grouped sections, the navigation bar and the disabled primary button.
- **Raised Slate** (surface-raised): buttons, text fields, steppers and dialogs.
- **Pressed Slate** (surface-pressed): the pressed state of the raised controls.
- **Row Line** (border): a line between rows. It fails 3:1 on the canvas, so it never marks a control alone.
- **Control Edge** (control-border): the outline of buttons and fields. It passes 3:1 on the canvas.
- **Chalk White** (text-primary): headings, body text and metrics.
- **Muted Steel** (text-secondary): labels, secondary text and unselected navigation items.
- **Disabled Steel** (text-disabled): disabled text and disabled icons.

### Status

- **Done Green** (success): the done icon of a recorded set or a saved change.
- **Caution Amber** (warning): the alert icon of a warning, such as a heart rate gap or a missing permission.
- **Danger Red** (danger): errors and confirmed destructive actions only.

### Heart rate zones

- **Zone 1 to Zone 5** (zone-1 to zone-5): Signal Blue at five strengths, from faint to full. They fill the zone bar, the zone swatch, the zone bands of a chart and the time-in-zone bars. Zone 1 and zone 2 are below 3:1 on Slate Surface, so the zone number always shows with them.

### Named Rules

**The One Accent Rule.** Signal Blue is the only accent. Use it for an action, a selection or focus, never for decoration. The zone colors are strengths of the same blue and show only a heart rate zone.

**The Token Only Rule.** Each color value is in `Tokens.axaml`. Each other file refers to a brush by name. `TokenContrastTests` measures each pair that a style uses.

**The Calm Finish Rule.** An ordinary Finish Workout is never red. Danger Red is only for an action that deletes data, after a named confirmation.

**The Not By Color Alone Rule.** Each status also has text and an icon. Color only supports them.

**The Icon Label Rule.** An icon replaces a word only where it labels a value. These values are the active time, the start, the end and the paused time. The number of exercises, the number of sets and the rest time also have an icon. The word stays in the accessible name of the value, for example "Sets 3". Actions, destructive actions, confirmations, warnings and field labels with a unit keep their words.

## Typography

**Body Font:** Inter, from the Avalonia.Fonts.Inter package. The Android host and the headless test app both load it, so the captures show the text layout of a device.

**Character:** One neutral sans serif face. The weight, the size and tabular digits make the hierarchy, not a second face.

### Hierarchy

- **Title** (semibold 600, 28 dp): the name of a screen, such as History. Also the name of the selected item, such as the current exercise.
- **Heading** (semibold 600, 20 dp): a section in a screen and the current exercise name.
- **Body** (regular 400, 16 dp): rows and descriptions. Button labels use the body size with medium 500, and a primary button label is semibold 600.
- **Label** (medium 500, 14 dp, Muted Steel): a field label and a caption. A navigation label has the label size with regular 400, and semibold 600 when its item is selected.
- **Metric** (bold 700, 36 dp, tabular digits): a timer, the heart rate and other live readouts.

### Named Rules

**The Tabular Number Rule.** Timers, heart rate, weights, reps and fields use tabular digits. A value does not move when it changes.

**The Scale With The User Rule.** Text follows the Android font scale. A label wraps on words. It is not clipped and it is not in a container with a fixed height. The one exception is a navigation label. It is one word, so it shrinks only as much as it must to fit its item.

## Layout

The layout is one column on a phone. The screen padding is 16 dp. The spacing scale is 4, 8, 12, 16, 24, 32 and 48 dp. Sections have more space between them than the rows in a section.

Top-level screens have a bottom navigation bar with three items: Train, History and Settings. Train has the open workout or the recovery card first. Below it are Start free workout, the repeat of the last workout and the routines with their Start. Settings has three groups: Training, Data and About. The Training group has the rest timer, the heart rate sensor and the heart rate zones. The Data group has Backup and Export database. Kynex shows metric units only, so Settings has no unit choice. Each entry is a row with an icon, a name and a chevron. The active workout screen hides the navigation bar and keeps its primary action at the bottom of the screen. Its header has only Back, Finish and Pause, on one line. The exercise name is the title of the screen. Sections are 32 dp apart, fields 16 dp, and a label is 4 dp above its control. The heart rate and the active time are quiet status rows with no card. A paused workout says so in a row at the top. While a rest runs, the rest bar sits above Complete set, so it shows without a scroll. The bottom bar has a line at its top edge. Last time, the working sets of the previous workout with the exercise, is a quiet line under the exercise name.

A History row names the exercises of the workout first, with the active time on the right and a chevron. The times and the number of sets are below. The workout detail and Edit workout have only icon actions in the header and the title in the body, so a long date wraps there. On the detail, Repeat workout is the primary action at the bottom. Save as routine and Delete are lower on the page. Each label and value list on the detail uses one line template. Labels share the left edge, and values share the right edge. In landscape, History, the detail and Edit workout center their content at 640 dp (`ContentMaxWidth`), so a value stays near its label. A heading inside a section, such as Sets or Time in zones, is body size and semibold (`subheading`). Help under a field is label size at normal weight (`hint`).

A routine on Train is a row like a History row. A full-width Start sits under it on one surface (`Border.group`). The exercise picker shows each group (Recent, Cardio, All exercises) as one surface with a 1 dp line between rows. A row with icon actions, such as an exercise or a set, uses `LabelValuePanel`. Its actions go under the text when both do not fit. Each label and value list on the detail uses `LabelValuePanel`. When the label and the value do not fit on one line, the value goes under the label.

Settings has three groups: Training, Data and About. Each group is one surface with a 1 dp line between rows. A sub-screen of Settings has Back in the header, the title in the body and a one-sentence hint below the title. A line separates its sections. The heart rate sensor screen marks the preferred sensor with a check in the list. Forget sensor shows only when a sensor is set. A quiet action, such as Remove, aligns its text with the content edge.

The screen for a store that does not open says first that the data is safe, in medium weight. The cause follows in secondary text, then what to do. The warning not to uninstall has the warning icon. The actions sit under the text, and the result of a save has a check or a warning icon.

The view becomes shorter when the keyboard shows, so the bottom action stays above the keyboard. Top-level screens keep one column and the bottom navigation bar in landscape. From 640 dp wide, the active workout has two panes. The inputs are on the left. The sets, the heart rate, the rest and the activities are on the right.

## Elevation & Depth

The system is flat. There are no shadows. Depth comes from tonal steps: the canvas, then a surface, then a raised surface. A pressed control moves one step lighter. A dialog uses the raised surface over the screen.

### Named Rules

**The Tonal Step Rule.** Show depth with a lighter surface, never with a shadow or a glow.

## Shapes

All controls and surfaces have corners with a 12 dp radius. Buttons and fields have a 1 dp outline in Control Edge. List rows and grouped sections have no outline. The current activity in a workout has a 2 dp border in Signal Blue. Icons use round caps and round joins.

## Components

### Buttons

- **Shape:** gently rounded corners (12 dp radius).
- **Primary:** Signal Blue with Night Canvas text, semibold, at least 56 dp high and full width. Use it only for the main action of a screen, such as Complete Set, Start or Save.
- **Pressed:** Pressed Blue. **Disabled:** Slate Surface with Disabled Steel text.
- **Secondary:** Raised Slate with Chalk White text, a 1 dp Control Edge outline and at least 48 dp high.
- **Quiet:** no background and no outline, with Muted Steel text. Use it for a secondary action, such as Discard, that asks a named question before it acts.
- **Danger:** Danger Red with Night Canvas text. Use it only to confirm a destructive action.
- **Icon:** no background, with a 24 dp icon and 12 dp padding, so the target is 48 dp. Each icon button has an accessible name.

### Steppers

A minus button and a plus button next to a numeric field, each 56 by 56 dp on Raised Slate. The field uses the heading size, bold, with tabular digits.

### Inputs / Fields

- **Style:** Raised Slate with a 1 dp Control Edge outline, a 12 dp radius and at least 48 dp high.
- **Focus:** the outline changes to Focus Blue.
- **Placeholder:** Muted Steel.

### Cards / Containers

- **Corner Style:** 12 dp radius.
- **Background:** Slate Surface on the canvas.
- **Shadow Strategy:** none. See Elevation & Depth.
- **Internal Padding:** 12 dp vertical and 16 dp horizontal.

### Heart rate visuals

- **Status line:** under the header of a strength workout, on the canvas with a row line below. It shows the active time, the live heart rate and a zone chip. It stays while the screen scrolls.
- **Zone chip:** a 12 dp swatch in the zone color and the text "Zone N", with a Control Edge outline and an 8 dp radius.
- **Zone bar:** five steps 10 dp high in the zone colors with 4 dp gaps. The current zone has a 2 dp Chalk White outline, a bold number and a marker above it. Without a live value it has no outline and no marker.
- **Trend:** the last 5 minutes as a 2 dp Chalk White line, 56 dp high, with a dot on a live value. A time with no value is hatched in the Row Line color. The line never bridges it.
- **Chart:** the heart rate over the workout, 200 dp high, on the zone bands at half strength. The zone limits are on the left, the zone numbers on the right and the minutes below. A text under it explains the hatching.
- **Time-in-zone bar:** the zone name, the time and the share on one line, then a bar 12 dp high in the zone color.
- **Rest bar:** the rest time in the title size and a 6 dp bar of the passed share in Signal Blue. Under them is the change of the heart rate since the set.

### Navigation

A bottom bar on Slate Surface with three items of equal width, each at least 56 dp high. Each item has an outline icon above a label. The selected item has a Pressed Slate pill behind its icon, Signal Blue for its icon and its label, and a semibold label. The pill and the weight mark the selection with the color, so the selection is not shown by color alone.

### Selection controls

Radio buttons and check boxes are the Fluent controls with Kynex colors. A checked control is Signal Blue with a Night Canvas glyph. Each one is at least 48 dp high.

### Dialogs

A question over the screen on Raised Slate, with a 12 dp radius and 24 dp padding. A destructive question names what it deletes.

## Do's and Don'ts

### Do:

- **Do** use a brush from `Tokens.axaml` for each color.
- **Do** give each icon-only control an accessible name.
- **Do** use the 4 dp spacing scale.
- **Do** keep the primary workout action at least 56 dp high, full width and above the keyboard.
- **Do** show an unknown or stale value as text, such as "Unavailable".

### Don't:

- **Don't** add a shadow, a glow, a gradient or a glass effect.
- **Don't** use Danger Red for Finish Workout.
- **Don't** use a status color as decoration.
- **Don't** add a second accent color or a second typeface.
- **Don't** use emoji as icons.
- **Don't** animate a heart rate value so that it looks live when it is stale.

## Decision log

- 2026-12-18, approved: heart rate zones are Signal Blue at five strengths, always with the zone number.
- 2026-12-18, rejected: a five-hue zone ramp from blue to red. It adds colors beyond the one accent.
- 2026-12-18, approved: live heart rate as the number, a zone chip, a zone bar and a 5-minute trend (mockup 1A).
- 2026-12-18, rejected: a large trend chart with zone bands as the live readout (mockup 1B).
- 2026-12-18, approved: the rest bar grows with the passed share and the change since the set (mockup 2B).
- 2026-12-18, rejected: a separate rest screen after Complete set (mockup 2A).
- 2026-12-18, approved: a status line under the header with the time, the heart rate and the zone (mockup 3A).
- 2026-12-18, rejected: an exercise tab strip with the status in the bottom bar (mockup 3B).
- 2026-12-18, approved: the detail shows a line chart on zone bands and a bar for each zone (mockup 4A).
- 2026-12-18, rejected: a zone timeline with one stacked bar in the detail (mockup 4B).
