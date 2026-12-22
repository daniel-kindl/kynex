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
  danger-text: "#F87171"
  # Heart rate zones: five hues from blue to red.
  zone-1: "#60A5FA"
  zone-2: "#4ADE80"
  zone-3: "#FACC15"
  zone-4: "#FB923C"
  zone-5: "#F87171"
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
  round: 28px
  round-compact: 24px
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
- Large touch targets: 48 dp for each control, 56 dp for primary workout actions. One exception: on a screen narrower than 336 dp, a day of the calendar is 48 dp high and at least 45 dp wide.
- Tabular digits for each number that changes.
- Outline icons from Tabler Icons with a 2 dp stroke on a 24 dp grid.

## Colors

The palette is a cool near-black neutral scale with one soft blue accent, three status colors and five heart rate zone hues.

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
- **Danger Red** (danger): errors and the confirm button of a destructive question.
- **Danger Text** (danger-text): the text and the icon of an action that deletes data, such as Discard workout or a remove button. Danger Red is too dark for text on Raised Slate (3.7:1), so this lighter red is used for text. It passes 4.5:1 on Night Canvas, Slate Surface and Raised Slate, not on Pressed Slate, so a pressed red action uses Raised Slate.

### Heart rate zones

- **Zone 1 to Zone 5** (zone-1 to zone-5): blue, green, yellow, orange and red. They fill the zone bar, the zone swatch, the zone bands of a chart and the time-in-zone bars. Each passes 3:1 on Night Canvas and on Slate Surface. The zone number always shows with them, so a zone never depends on color alone. Each zone hue differs from each status color. Zone 5 has the value of Danger Text, which marks an action, never a zone.

### Named Rules

**The One Accent Rule.** Signal Blue is the only accent. Use it for an action, a selection or focus, never for decoration. The zone hues are the one exception, and they show only a heart rate zone.

**The Token Only Rule.** Each color value is in `Tokens.axaml`. Each other file refers to a brush by name. `TokenContrastTests` measures each pair that a style uses.

**The Calm Finish Rule.** An ordinary Finish Workout is never red. Red is only for an action that deletes data. The action uses Danger Text. When it deletes training data, it asks a named question, and the confirm button uses Danger Red.

**The Not By Color Alone Rule.** Each status also has text and an icon. Color only supports them.

**The Icon Label Rule.** An icon replaces a word only where it labels a value in a row or a bar. These values are the number of sets in a History row or an exercise row, and the rest time. The word stays in the accessible name of the value, for example "Sets 3". The workout detail keeps its words. Actions, destructive actions, confirmations, warnings and field labels with a unit also keep their words.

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

Top-level screens have a bottom navigation bar with three items: Train, History and Settings. Train has the open workout or the recovery card first. Below it are Start free workout, the repeat of the last workout and the routines with their Start. Settings has three groups: Training, Data and About. The Training group has the rest timer, the get-ready time before a timed set and the timer alerts. It also has the heart rate sensor and the heart rate zones. The Data group has Backup and Export database. Kynex shows metric units only, so Settings has no unit choice. Each entry is a row with an icon, a name and a chevron. The active workout screen hides the navigation bar and keeps its primary action at the bottom of the screen. Its header has only the active time and the heart rate, on one line. Back is the system gesture. The exercise name is the title of the screen, with a chevron, and it opens the workout sheet. The sheet is a bottom sheet over a scrim. It lists the exercises with their progress. Each has a ⋮ button that opens its actions in the row: move up, move down and remove. Remove is red and asks first. The sheet also has Add exercise, Heart rate sensor, Discard workout in red and Finish workout. Finish is never red. The scrim, the Close button and the Android back action close the sheet. Sections are 32 dp apart, fields 16 dp, and a label is 4 dp above its control. The heart rate and the active time are quiet status rows with no card. A paused workout says so in a row at the top. The bottom bar has a line at its top edge. It holds a row with the Pause square, 56 by 56 dp with the icon only, and the primary action next to it. While the workout is paused, the square is the action button with the Play icon, and Complete set is off. While a rest runs, the rest strip sits above that row, so it shows without a scroll. Last time is quiet text under the exercise name, with "Exercise N of M" above it. Its first line is "Last time · 12 Dec", the date of the previous workout with the exercise. Each line below is a group of equal sets in a row, such as "3 sets of 65 kg × 5", in set order. It shows three groups at most, then "+N more".

The set log of a strength exercise follows the title. First come the done sets, as rows on one surface. Each has its number, its values in tabular digits and a green check. A warm-up set says so in its number text. A tap on a row opens it in place as a card with a 2 dp Control Edge border. The card has the number with Delete, a red trash icon, on its right. Then come the capsule steppers. Last are Cancel as quiet text and Save, a confirm button that fills the row. Save is named "Save set N". One row is open at a time. Then comes the current set, a card with a 2 dp Signal Blue border. It has the heading "Set N", a Warm-up choice and the capsule steppers. After Complete set, the screen scrolls the next current set into view above the bottom bar, so its steppers never hide below the fold. Warm-up is an outlined choice. When it is on, it has a raised surface, the Signal Blue border and a check mark, so color is not the only sign. While a done set is open, the current set is one line, "Set N · in progress", and Complete set is off. Then come the planned sets, as gray rows with an outline and no fill. Each has its number and target values in disabled text, with no check. A screen reader reads one as "Set 3, planned, 100 kg × 5". Only a field that the user changed carries, each field on its own. An unchanged offer is no reference. A changed value carries to the later sets, so the gray rows follow the input at once and the next set opens with it. A pyramid keeps its steps. Until the set is saved, a changed input has a 2 dp Signal Blue outline. Its help text says "Changed from 100 kg", so color is not the only cue. While the store saves a set, Complete set shows a turning loader icon and "Saving set N", and it cannot be tapped. During a save or a delete, no done set opens, Next is off, the steppers and the Warm-up toggle are off, and Back changes nothing. An open set takes the focus to its first stepper, and its header is named "Close Set N". When it closes, the focus returns to its row. After the last planned set, the current set card stays for an extra set. A full-width 56 dp button below the log says "Next: <exercise>", or "Finish workout" on the last activity. Finish is never red. From 640 dp wide, the title is on top. The current set is on the left, and the done and planned sets are on the right.

A History row names the exercises of the workout first, with the active time on the right and a chevron. The times and the number of sets are below. The workout detail and Edit workout have only icon actions in the header and the title in the body, so a long date wraps there. On the detail, the name of a strength exercise or a cardio activity opens its page. The name has a chevron and no fill, so it keeps the left edge of its sets. The page starts with one row of choices for the metric. The latest and the best value follow, then one chart. Last is the best weight for each rep count. The chart is a Chalk White line with a dot for each workout and hairlines at round values. The page of a cardio activity has the same parts without the records. Its pace axis is reversed, so a faster pace is higher. A chart icon at the right of the History title opens the sets per muscle, so the list keeps its place. Under the title is one row of two choices, List and Calendar. The calendar has the month between two arrows, then the days from Monday, at the full width of the screen. A day with a workout is a button with a semibold number and a 6 dp Chalk White dot. The selected day has the look of a choice, with the raised surface and the Signal Blue border. Other days are Muted Steel text. Days after today are dimmed, except the selected day. Under the days is the selected date with its workouts, as in the list. The page of the sets per muscle has one row for each muscle. The row has its name, a bar 12 dp high in Chalk White and its sets in tabular digits. The names, the bars and the values each share an edge. On the detail, Repeat workout is the primary action at the bottom. Save as routine and Delete are lower on the page. Each label and value list on the detail uses one line template. Labels share the left edge, and values share the right edge. In landscape, History, the detail and Edit workout center their content at 640 dp (`ContentMaxWidth`), so a value stays near its label. A heading inside a section, such as Sets or Time in zones, is body size and semibold (`subheading`). Help under a field is label size at normal weight (`hint`).

A routine on Train is a row like a History row. A full-width Start sits under it on one surface (`Border.group`). The exercise picker shows each group (Recent, Cardio, All exercises) as one surface with a 1 dp line between rows. A row with icon actions, such as an exercise or a set, uses `LabelValuePanel`. Its actions go under the text when both do not fit. Each label and value list on the detail uses `LabelValuePanel`. When the label and the value do not fit on one line, the value goes under the label.

Settings has three groups: Training, Data and About. Each group is one surface with a 1 dp line between rows. A sub-screen of Settings has Back in the header, the title in the body and a one-sentence hint below the title. A line separates its sections. The heart rate sensor screen marks the preferred sensor with a check in the list. Forget sensor shows only when a sensor is set. The heart rate zones screen has the maximum heart rate, then one zone table. Each zone has a row with its color, its name, the start field in percent and the saved range in bpm. The range goes under the row when both do not fit. A quiet action, such as Remove, aligns its text with the content edge.

The screen for a store that does not open says first that the data is safe, in medium weight. The cause follows in secondary text, then what to do. The warning not to uninstall has the warning icon. The actions sit under the text, and the result of a save has a check or a warning icon.

The view becomes shorter when the keyboard shows, so the bottom action stays above the keyboard. Top-level screens keep one column and the bottom navigation bar in landscape. From 640 dp wide, the active workout has two panes. The inputs are on the left, and the sets are on the right. A cardio activity has the heart rate, the time and the large zone bar on the left. The trend and the values are on the right. Strength and cardio share the full-width header. The bottom bar and its rest strip keep the full width. The exercises are in the workout sheet, which opens over both panes.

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
- **Quiet:** no background and no outline, with Muted Steel text. Use it only to dismiss. Each Cancel is quiet, in a card and in a question. An action that does work, such as Search again or Use the default limits, is at least a secondary button.
- **Confirm:** a secondary button with a 2 dp Signal Blue border (`Button.confirm`). It saves a card, such as Save in an open set, Add target or Save values. The primary button of the screen stays the main action. In a card, a quiet "Cancel" comes first and Save fills the rest of the row. Its accessible name says what it cancels.
- **Danger:** Danger Red with Night Canvas text. Use it only to confirm a destructive action.
- **Destructive:** a secondary button with Danger Text and the trash icon before its text (`Button.destructive`). Use it for each action that deletes data, such as Delete workout, Delete routine, Discard or Forget sensor. In a set header and a row it is the trash icon only. It is never quiet text. An action that deletes a workout, a set, an exercise or a routine asks a named question first. Forget sensor acts at once, because it deletes no training data.
- **Icon:** no background, with a 24 dp icon and 12 dp padding, so the target is 48 dp. Each icon button has an accessible name.
- **Choice** (`ToggleButton.choice`): an outlined segment for one of a few options, such as a timer alert or Warm-up. The chosen one has a raised surface, a 2 dp Signal Blue border and a semibold label.
- **Bottom bar** (`Border.bar`): a sub-screen with one main action that ends it has it in the bottom bar, such as Save zones or Done. A tab screen and a prompt tied to a state, such as Allow Bluetooth or Save a copy, keep the action next to its text. On Backup and restore, Save backup file is in the bottom bar. Open backup file and a merge Restore are confirm buttons.
- **Row menu:** an exercise row has a ⋮ button. It opens Move up, Move down and Remove in the row (`ActivityActionsView`). The workout sheet, the routine editor and Edit workout share it.

### Steppers

**Capsule stepper:** each number with − and + is one outlined box with round ends (`Border.capsule`). It has the − button, the value and the + button. The buttons have no fill and no outline. The value of an input has no fill and no visible outline, at least 72 dp wide (`InlineValueWidth`). Focus and a changed value still show its outline in blue. It uses the heading size, bold, with tabular digits. A value that only the steppers change, as in Settings, is semibold body text at least 40 dp wide. In a workout the buttons are 56 dp. Elsewhere they are 48 dp (`compact`), as in Settings, the routine editor and Edit workout. The name is on the left and the capsule on the right of one row (`SetEntryView`). When both do not fit, as with large text, the capsule goes under the name. The capsules of one card or group share one width and end on one edge. A set card shows a short name, such as "Weight", with the unit on the line below. The accessible name keeps the unit, such as "Weight (kg)".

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

- **Header:** on the canvas with a row line below, above the content. It shows the active time and the heart rate with its unit. Without a live value it shows a dash with the warning icon, or "No sensor". A cardio activity has the same header, so the time and the heart rate stay visible while the body scrolls.
- **Zone strip:** under the header of a strength workout. The text "Zone N" is on the left, and the zone bar fills the rest of the width. Without a live value, the strip says why in secondary text, and it offers Allow Bluetooth when the permission is off. A pause, a cardio activity and no sensor hide it. Without configured zones, only the zone bar hides, and a sensor problem still shows.
- **Zone bar:** five steps 10 dp high in the zone colors with 4 dp gaps. The other zones are dimmed to 35 %. The current zone is at full strength. It has a 2 dp Chalk White ring 2 dp outside it, a bold number and a marker above it. The gap keeps the ring visible on the light zone hues. Without a live value, all steps are dimmed, with no ring and no marker.
- **Large zone bar:** the zone bar of a cardio activity, in the body. Segments are 20 dp high with 6 dp gaps, on one baseline. The current segment is 32 dp high, with the 2 dp ring, the gap and the marker as in the small bar. The zone numbers are below. The heading "Zone N" above the bar repeats the zone as text, because Zone 1 and Zone 2 do not reach 3:1 on the surface. Without a live value, the heading says "No current zone", and all segments are dimmed.
- **Cardio body:** the title and state, then the heart rate and the elapsed time, then the large zone bar, then the 5-minute trend. The heart rate is the large metric. The elapsed time is next to it, or under it when both do not fit. Distance and resistance are one row, "Distance and resistance", with a chevron and the saved values under it. The row is a toggle button. Its name says collapsed or expanded. Before Start and while the block runs, the row is collapsed. After Stop, the inputs and Save values are open, and the row is gone.
- **Cardio primary action:** Start before the block starts, and Stop while it runs. After Stop with an activity left, it is "Next: <activity>", which selects the next later activity that is not done. Without one, it selects an earlier cardio block that is not done. With none left, it is Finish workout, with the same question as the workout sheet. Typed distance and resistance are saved first, also for Finish in the sheet, another activity and a new activity. Pause and Resume keep them. A value that is not valid keeps the user on the block. Pause stays beside it, because it pauses the workout.
- **Trend:** the last 5 minutes as a 2 dp Chalk White line, 56 dp high, with a dot on a live value. A time with no value is hatched in the Row Line color. The line never bridges it.
- **Chart:** the heart rate over the workout, 200 dp high, on the zone bands at a quarter strength. The line keeps at least 3:1 on each band. The zone limits are on the left, the zone numbers on the right and the minutes below. A text under it explains the hatching.
- **Time-in-zone bar:** the zone name, the time and the share on one line, then a bar 12 dp high in the zone color.
- **Rest strip:** one row above the bottom bar. It has the rest time in the title size and a 6 dp bar of the passed share in Signal Blue. It also has −15 and +15 in a 56 dp capsule, and Skip as an icon button. With the largest font the buttons go under the time. It shows no change of the heart rate. When the time is over, the row says "Rest over" with a check icon for 10 s. Then it hides. A new set or Skip hides it at once.

### Timed set

- **Start:** a timed set is an exercise measured in time. Its primary action is "Start set N · 1:00", with the Pause square beside it. The duration stepper and the weight stay above it until Start. Below the inputs, "Log set without the timer" is a secondary button that saves the typed time as before.
- **Lead-in:** after Start, a get-ready count of 0, 3, 5 or 10 s shows in the ring, with the text "Get ready". The default is 3 s, set in Settings under Training. The primary action is "Cancel set N".
- **Ring:** 220 dp wide, with a 12 dp stroke and round caps. The track is Raised Slate, and the arc is Signal Blue. The arc runs clockwise from the top over the passed share of the target. The time left is in the center in bold tabular digits at 56 sp, with "left" under it. It replaces the duration stepper while the timer runs. The primary action is "Stop set N". In landscape the ring is 168 dp and sits in the left pane.
- **Overtime:** an exercise can count on past the target. The ring is then full and amber (Warning), the center says "+0:12", and "Past the target" and the held time ("0:22 held") are under it. The text carries the state, so it never depends on the color.
- **Accessible name:** the ring says "N seconds left", "N seconds over" or "Starts in N seconds". The caption changes only when the state changes. It is the only polite live region of the ring, so a screen reader does not read every second.
- **Weight:** the weight is editable before Start and locked while the timer runs.
- **Pause:** the Pause square pauses the workout and the timer together, and Resume continues both. The caption says "Paused" and does not change while it lasts. Stop and Cancel are off while paused, so the user resumes first. A pause at the target saves the set first.
- **Leaving the screen:** the timer belongs to the process. It keeps running and saves at the target on another screen, such as the sensor screen or another tab. The workout screen shows the same timer, with its weight, target and warm-up mark, when it opens again. Add exercise is off while the timer starts, runs or saves. A save that fails on another screen comes back as a draft in the duration input.
- **Not saved:** only if the process ends while a timed set runs, nothing is saved. The next time the workout opens, a row in the warnings group says "Set N was not saved" with a Dismiss button. The row never comes back after a dismissal.
- **Timer alerts:** a row in Settings under Training, below the get-ready time. It has the name and three equal segments in one row (`EqualRowPanel`). They are Sound (the default, named "Sound and vibration"), Vibration and Off. The chosen segment has a raised surface, a 2 dp Signal Blue border and a semibold label. So the state does not depend on color only. When a label does not fit its segment, as with large text, the segments stack. The rest timer and the get-ready time above it are compact capsule steppers. The choice caps what the ringer mode of the phone allows, and it applies to a timed set and to a rest.
- **Alerts:** the last 3, 2 and 1 s of the lead-in and of the run each give a short vibration and a tick. The target gives a long vibration and a tone. A rest gives the same ticks and end alert. With overtime the target alert comes once. The ringer mode caps them: silent gives nothing, vibrate gives vibration only.
- **Notification:** while a timed set or a rest counts, the workout notification shows the exercise and set, or Rest, with the system chronometer. It counts down to the end. In overtime it counts up. A timed set has a Stop set action, and Cancel set in the lead-in. A rest has no new action. Pause and Finish stay.
- **Count on past the target:** a check box in the routine editor under Timer, for an exercise measured in time. It is stored for the exercise, not for the routine.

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
- **Don't** use Danger Red or Danger Text for Finish Workout.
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
- 2026-12-18, approved: heart rate zones in five hues: blue, green, yellow, orange and red. The other zones are dimmed, and the current zone has a ring with a gap.
- 2026-12-18, superseded: heart rate zones as Signal Blue at five strengths.
- 2026-12-18, superseded: the rejection of a five-hue zone ramp. The owner chose the hues.
- 2026-12-18, approved: each action that deletes data is red (Danger Text). Its confirm button stays Danger Red.
- 2026-12-18, approved: the active workout uses the set log (A1). It shows the done sets, the current set with its steppers and the planned sets as gray ghosts. A done set opens in place to edit or delete it.
- 2026-12-18, approved: the active workout header has only the time and the heart rate. The zone strip under it spans the width (H2). It is shown for strength only, and hidden on pause and without a sensor. A stale value shows a dash with the warning icon, and the reason in the strip.
- 2026-12-18, approved: Back, Pause and Finish leave the header (P1). Back is the system gesture. Pause is a 56 dp square beside the primary action. Finish, Discard and the exercises are in a workout sheet that opens from the title.
- 2026-12-18, superseded: the status line under the header (mockup 3A). The header strip replaces it.
- 2026-12-18, approved: the rest strip is one row: the time, the bar, −15, +15 and Skip. "Rest over" shows for 10 s, then the strip hides.
- 2026-12-18, superseded: the change of the heart rate since the set in the rest bar (mockup 2B).
- 2026-12-18, approved: a changed weight or reps carries to the later sets of the same target value. The gray rows follow the input at once. A changed input has a Signal Blue outline and a help text until the set is saved.
- 2026-12-18, approved: after the last planned set, Complete set stays the primary action, and a Next or Finish workout button shows in the body (E1). The primary action becomes Finish workout only when nothing is left to log.
- 2026-12-18, rejected: the primary action turns into Next exercise after the last planned set (E2).
- 2026-12-18, approved: cardio shows a large heart rate, a large zone bar and the trend, with no header strip. Distance and resistance are collapsed until Stop (K2). The header with the time and the heart rate stays on cardio.
- 2026-12-18, approved: after a cardio Stop with activities left, the primary action is Next: <activity>. With nothing left to log, it is Finish workout.
- 2026-12-18, rejected: distance and resistance only after Stop (K1). Rejected: the focus-set layout (B) and the rest in the status line (C).
- 2026-12-18, approved: a timed set has a lead-in, a countdown ring and Stop. At the target it saves the set, or with overtime set on the exercise, it counts on until Stop. A timed set and a rest end with ticks, a vibration and a tone, as set in Timer alerts.
- 2026-12-18, approved: the lead-in is 0, 3, 5 or 10 s, default 3 s, in Settings under Training. Stop before the target saves the real time. Pause freezes the lead-in and the timer, and a process that ended during a timed set saves nothing and says so once.
- 2026-12-18, approved: the timed set slice has no alerts. A seam in Kynex.Core lets the next slice add ticks, a vibration and a tone without a change of the timer.
- 2026-12-18, decision: the Count on past the target setting is in the routine editor, because no other screen edits the rest default of an exercise. A timed set can still be logged by hand with Log set without the timer.
- 2026-12-18, approved: Timer alerts in Settings under Training offer Sound and vibration (the default), Vibration and Off. The sound follows the silent mode of the phone.
- 2026-12-18, decision: the three choices are outline pills with a check mark, not a segmented control. Kynex has no segmented control, and the pills wrap at the largest font. The mockup toggle Count down 3-2-1 is not built.
- 2026-12-18, superseded: the timed set slice has no alerts. The alerts come with this slice.
- 2026-12-18, approved: a timed set and a rest end with ticks at 3, 2 and 1 s, then a long vibration and a tone. The sound follows the silent mode. The timers keep working with the screen off through the recording service, and the notification shows the countdown with Stop.
- 2026-12-19, decision: the notification Stop is Cancel set during the lead-in, as the screen has Cancel there. A rest that ended more than 10 s before a check gives no late alert. The mockup progress bar and Pause beside Stop are not built, because Pause already is an action.
- 2026-12-19, approved: after Complete set, the next set scrolls into view (mockup 1A).
- 2026-12-19, rejected: fold the done sets into one row (mockup 1B).
- 2026-12-19, approved: set cards with inline steppers and no outlines inside the card (mockup C). An open set has Delete as a trash icon in its header, then Cancel as quiet text and Save.
- 2026-12-19, rejected: a big "65 kg × 5" readout with small steppers (mockup D), and Save in the bottom bar (mockup 2B).
- 2026-12-19, approved: Settings › Training with inline steppers and the timer alerts as one row of equal segments (mockup 3A).
- 2026-12-19, rejected: each Training setting as a value row that opens a sheet (mockup 3B).
- 2026-12-19, approved: quiet text only for a dismiss. Search again and Use the default limits are secondary buttons (mockup 4A).
- 2026-12-19, rejected: actions as Signal Blue link text (mockup 4B).
- 2026-12-19, approved: heart rate zones as one table, a row for each zone with its start and its range. The end of zone 5 has no field (mockup 5A). The default ends it at the maximum. A stored end below 100 % stays as it is, and Use the default limits resets it.
- 2026-12-19, rejected: the six fields with shorter labels, two to a row (mockup 5B).
- 2026-12-19, approved: one control kit on every screen. One capsule stepper, 56 dp in a workout and 48 dp elsewhere (mockup S1).
- 2026-12-19, rejected: the Settings timers as choices instead of steppers (mockup S2).
- 2026-12-19, approved: Last time as a date line and a line for each group of equal sets (mockup L1).
- 2026-12-19, rejected: the last value next to each set (mockup L2).
- 2026-12-19, approved: each delete is a secondary button with red text and the trash icon (mockup D1).
- 2026-12-19, rejected: a red outline for a delete (mockup D2).
- 2026-12-19, approved: each Cancel is quiet text. A screen with one main action has it in the bottom bar. Each exercise row moves and removes from its ⋮ menu.
- 2026-12-19, decision: a group of Last time holds equal sets in a row only, so the lines keep the set order. Warm-up uses the choice style and keeps its check mark, since it is one toggle.
- 2026-12-19, superseded: the timer alerts as outline pills with a check mark. They are choice segments.
- 2026-12-19, approved: the rest strip capsule is 56 dp, as each capsule in a workout.
- 2026-12-19, approved: fewer and shorter hints on Backup, the store error screen and the routine editor. The data safety warnings stay.
- 2026-12-19, approved: Save backup file in the bottom bar of Backup and restore. Last time keeps the wording "3 sets of 65 kg × 5".
- 2026-12-22, approved: a calendar in History, with a choice between List and Calendar at the top. A tap on a day shows its workouts.
- 2026-12-22, approved: on a screen narrower than 336 dp, a day of the calendar can be 45 dp wide.
- 2026-12-22, decision: a row of choices takes the widths of its labels before it stacks, so two choices stay on one line with large text.
