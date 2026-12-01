---
title: Reviewing with a game controller
section: Reviewing
order: 26
summary: A DualSense (or any SDL game controller) as a review instrument and as a way to drive the whole application — the two button maps, the light bar coloured by confidence, the vibration, the touchpad gestures, the on-screen keyboard and file browser.
---

# Reviewing with a game controller

A review pass is a few thousand small decisions made with the eyes on the evidence. A game
controller keeps both hands still and the eyes on the screen: the verdict is under the right thumb,
navigation under the left, the retention view on the sticks and triggers, and the controller itself
reports back through its light bar and its vibration. MIL-X reads a PlayStation **DualSense** in
full — touchpad and both motors included — and any other controller SDL knows by the same button
positions.

In review mode the controller acts where the keyboard's review keys act: in the Analytics
workspace, or with the ion table in its own window (see [[review-tags]]). In navigation mode it
drives everything else. It is ignored while another application is in front, so a controller left
on the desk does nothing behind a browser.

## Connecting it

Pair the DualSense with macOS once: hold **PS** and **Create** until the light bar flashes, then
pick it in System Settings ▸ Bluetooth. A USB-C cable works too and has the lower latency.

MIL-X reads controllers through **SDL2**, which it loads when it starts. Install it with
`brew install sdl2`; an application bundle built on a Mac that has it carries its own copy. Without
SDL2 everything else works as before and the controller window says what is missing. **View ▸ Game
controller (DualSense)…**, or *Button map* in the controller's menu (**Options**), opens that window.

## What the buttons do, on screen

While a controller is connected a strip sits at the foot of the main window, as in a console game:
the mode, the area focus is in, and what each button does *right now*. It changes with the control
that has focus — ✕ reads *Press* on a button, *Type* on a field, *Review from here* on the ion
table — and holding L1 swaps it for the second layer, so the chords are read off the screen rather
than remembered.

## The map

The controller window draws the controller with every button labelled, live: a pressed button
lights up, the sticks move, the fingers on the touchpad show, and holding L1 brings the second
layer forward. The labels come from the same table the controller is read with, so the picture
cannot describe a layout the controller does not have. It follows the manual's language.

| Control | Alone | With L1 held |
| --- | --- | --- |
| ✕ Cross | Confirm, next feature (pressed again on a confirmed feature: takes the confirmation back and stays) | Tag: low quality spectrum |
| ○ Circle | Misannotation, next feature (pressed again on a rejected feature: takes it back and stays) | Tag: coelution |
| □ Square | Magnify the sample in focus | Tag: overannotation |
| △ Triangle | Re-integrate all samples with the window in the boxes | Re-integrate this sample only |
| D-pad → / ← | Next / previous feature (held: repeats) | Next / previous workspace: leaves the review |
| D-pad ↑ | Next unreviewed | |
| D-pad ↓ | Integration window back to the run's | Clear tags |
| R1 | Next evidence tab | Previous evidence tab |
| L3 / R3 | Reset the retention view / zoom to the peaks | |
| Create | Undo | Redo |
| Options | The menu (hold: navigation mode) | Save review |
| Mute | Vibration on and off | |
| Touchpad click | Set the window / keep the measurement | |

L1 is a shift key and never acts on its own. The softer tags do not move on to the next feature:
they ask for a second look. **PS** is left alone because macOS opens Launchpad with it; turn that
off in System Settings ▸ Game Controllers if it gets in the way.

The analogue controls:

- **Left stick** — up and down step through the features, faster the further it is pushed, so the
  right thumb stays on the verdict buttons; left and right pan the retention time of the peak
  panels, slowly near the centre and fast at the edge.
- **Right stick** — left and right move the sample in focus; up and down turn the pages of the
  panels.
- **L2 / R2** — zoom out and in; the pressure is the speed.
- **L1 held + the two sticks** — the two edges of the integration window, one under each thumb:
  the left stick moves where it starts, the right stick where it ends. A light push moves a
  thousandth of a minute at a time, a full push crosses the view; a tick marks each crossing of the
  run's own borders and of the apex. The window is drawn on every panel and written to the
  integration boxes as it moves, so **△** then applies exactly what is on screen to all samples —
  or, L1 still held, to the sample in focus.


## Two modes: review and navigation

The controller has two layouts. **Review mode** is the one above: a feature-by-feature pass through
the ion table. **Navigation mode** drives the whole application — every workspace, every dialog,
every field — with no mouse and no keyboard. Hold **Options** for a moment to switch, or choose
the first line of the menu; **✕ on the ion table** in navigation mode starts the review on the
selected feature, the way pressing play would. MIL-X also switches by itself: entering
the Analytics workspace with a result loaded starts review mode, leaving it starts navigation, and
any dialog in front is always navigated. The light bar is white in navigation mode.

Two things keep the review from being a place the controller cannot leave. In review mode
**L1 + D-pad → / ←** goes to the next or previous workspace, which ends the review. And L1 / R1 in
navigation mode pass *through* Analytics without starting the review: the controller stays a
remote there, with focus on the ion table, until ✕ is pressed on it or Options is held.

### The menu (Options)

A tap of **Options**, in either mode, opens one list of everything that can be done from where you
are — what a pause menu is to a game:

- **Now** — start or leave the review, save it, jump to the next unreviewed feature;
- **Go to** — every area of the screen by name; choosing one puts focus in it;
- **On this screen** — every button, switch and field of the workspace under its area's name. A
  button is pressed from the list (a switch shows ☑ or ☐); a field (→) is jumped to;
- **Workspaces**, the **controller**'s own switches (the button map, vibration), and every command
  of the **menu bar** with its path, the recent projects included.

✕ runs the line, ○ closes, **L1 / R1** jump from section to section; what cannot be done at the
moment is shown dimmed and stepped over. The list is read off the window as it is, so it never
offers something that is not there. In review mode this is how the toolbar is reached without
leaving the review: Options, pick *Split isomer* or *Export reviewed table…*, and you are back on
the feature.

### Areas

The screen is read as a handful of named **areas**, not as eighty loose controls: in Analytics,
*Batch and export*, *Filters*, *Ion table*, *Verdict*, *Peak grid*, *Integration*, *Peak panels*
and *Evidence*; in Explorer, *Display*, *Samples and channels*, *Trace and channel*, *Chromatogram*,
*Scan and selection*, *Spectrum* and *Peaks and tools*; in Method, *Method file* and one area per
section of the form (*Data type*, *Peak detection*, *Identification*…); in Samples, *Sample actions*
and *Sample table*; in Statistics, *Dataset*, *Analyses* (the list of pages) and each page's panels
under their own headings. The menu bar, the workspace tabs, the log and the run's progress are areas
too. **L2 / R2** hop to the previous and
next area — its name shows beside it for a moment, with an outline — and each area remembers where
focus was, so coming back lands where you left. The D-pad moves *inside* the area it is in and
leaves it only when nothing lies further that way.

| Control | Navigation mode |
| --- | --- |
| D-pad | in a table or a list ↑ ↓ walk the rows, and leave it past the first and the last; everywhere else focus moves to the nearest control that way, inside the area first |
| Left stick | always moves focus to the nearest control, whatever has it |
| L2 / R2 | previous / next area of the screen |
| ✕ Cross | presses what has focus: a button, a check box, a tab, a list entry; opens a drop-down; on a text field, opens the on-screen keyboard; on the ion table, starts the review; on a number box, a cell or a line of a tree, see below |
| ○ Circle | back: closes a drop-down, a menu, a dialog, a magnified panel |
| □ Square | backspace in a text field, folder up in the file browser; **L1 + □** opens the context menu of what has focus (or of what is under the cursor) |
| △ Triangle, Options | the menu |
| L1 / R1 | previous / next workspace; in a dialog, its tabs. L1 tapped alone; held, it is the second layer |
| Create | next control in reading order; **L1 + Create** the previous one |
| Right stick | scrolls what is under focus (or under the cursor); on a number box, turns the number |
| Touchpad | a trackpad: one finger moves a cursor, a click clicks, a click held and moved drags; **L1 + click** is a ⇧-click, so a ⇧-drag across a peak panel draws an integration window as with the mouse |

Three kinds of control have a way of their own:

- **Number box** (the Method's parameters, the Explorer's smoothing). Passing over one never changes
  its value. **✕** hands the D-pad to the box, which is then filled in: **↑ ↓** add and take one
  step, **▸ ◂** ten steps; **✕** again opens the keyboard to type the number, **○** is done.
- **Table that can be edited** (the sample table, the one in the new-project wizard). **↑ ↓** walk
  the rows and **◂ ▸** the columns, with the frame on the cell; past the first or the last column,
  focus leaves the table. **✕** acts on the cell: opens its drop-down, ticks its box, or opens the
  keyboard for its text — what was typed is written when the keyboard is closed with *Done*, and
  text that is not a value of the column (a word in a number column) changes nothing.
- **Tree** (the Explorer's samples and channels). Every line is a stop: **↑ ↓** go line by line,
  **▸** opens a line, **◂** closes it or goes up to the line above. **✕** ticks or unticks a
  channel; on a sample or a file, selects it and opens it.

When a dialog closes, the window under it comes forward again and focus goes back to it.

Focus is shown by a thick glowing frame that glides from one control to the next and stays on it
when the window is resized or a splitter moved; it is only drawn while a controller is connected. Where it goes is
decided by geometry, as on a television: among the controls on screen wholly in the direction
pressed, the nearest along that direction, with sideways distance counting double so a move stays
in its row or column. Only what can be seen takes focus; a strip wider than the window (the
filters) scrolls as focus walks along it. Passing over a drop-down or a number box never changes
it: ✕ opens the one, the right stick turns the other.

**Typing.** Cross on a text field opens a keyboard of buttons, with the Portuguese accents: the
D-pad moves between keys, Cross types, Square erases, Circle cancels (the text goes back to what it
was), *Done* keeps it, *↵ Enter* keeps it and presses Enter in the field, for a filter or a search.

**Files.** macOS's own open and save panels live outside the application, where a controller cannot
reach. While the controller has been used in the last twenty seconds, MIL-X answers every file
dialog with its own browser instead: Cross walks into a folder or chooses a file (or marks it, when
several may be chosen), Square goes up, the places — Home, Desktop, Documents, Downloads, Volumes —
are at the end of the list, and a data folder such as an Agilent `.d` is chosen as a file. A save
asks for its name through the keyboard. With the mouse, the usual panels come back.

**Menus.** The menu bar is built for a pointer; the menu lists all its commands instead, each with
its path, the ones unavailable at the moment shown and skipped, the recent projects included.

What navigation mode does not reach: the macOS menu bar at the top of the screen and other
applications. Everything inside MIL-X's windows is reachable.

## The light bar: confidence, then the verdict

Before you have judged a feature, the light bar shows how much its annotation deserves to be
believed, from red through amber to green, at less than half brightness: it is there to say where
to look before deciding. Once the feature has a verdict, the verdict takes the bar over at full
brightness — pure green for **confirmed**, pure red for **misannotation** — whoever gave it, the
controller, the keyboard or the mouse. The softer tags (low quality, coelution, overannotation) do
not change the colour. Undo the verdict and the confidence colour comes back. The controller window
shows the number, its parts and the verdict.

The index multiplies two halves. The **annotation** half is how the name was reached — a full
spectral match, a low-score suggestion, a mass alone, or nothing — scaled by MS-DIAL's total score,
and lower without MS/MS. The **peak** half is whether there is a chromatographic peak behind it:
signal-to-noise on a log scale (3 counts as nothing, 100 as full marks) and the fill percentage.
Two penalties follow: an ion the run marked as an isotope of another (halved), and a feature the
blanks carry as well (down to 0.3 at a blank of 50 % of the samples). The annotation weighs more,
because the light is about the name: a perfect peak with no name shows red.

It is a **triage index**, built to order attention. It has not been calibrated against a set of
known identities and must not be reported as a probability.

## The vibration

Each pattern means one thing:

| Felt | Means |
| --- | --- |
| a barely-there tick on arrival | the new feature's confidence is high |
| a firmer tap on arrival | medium |
| two heavy thumps on arrival | low: look before you press ✕ |
| a crisp tick, then the arrival | confirmed |
| two short thumps, then the arrival | misannotation |
| a small detent while drawing a window | an edge crossed the run's own border or the apex |
| a double tick on the ruler | the two peaks are a known distance apart |
| one long buzz | the end of the list, or every feature in the filter reviewed |
| a low buzz | the action could not be done (nothing selected, no window, an exported result) |

The strength is set in the controller window; **Mute** on the controller turns it off and on.

## Drawing an integration window with two fingers

With the peak panels on screen, put two fingers on the touchpad. In navigation mode on Analytics
this starts the review by itself, since two fingers are never the cursor. The touchpad's width stands for
the retention range the sample in focus shows, so the left finger is the window's start and the
right one its end, and a dashed window labelled *touchpad* follows them on every panel. A detent
marks each crossing of the run's own borders and of the apex. **Click** the touchpad to set the
window in the integrate strip; lifting the fingers without clicking cancels it. Then **△** applies
it to every sample, or **L1 + △** to the sample in focus — the same re-integration as
[[reintegration]], with the same definitions of height and area.

## Measuring Δm/z with two fingers

With the **MS/MS** or **Isotopes** evidence tab showing, hold **L1** as the two fingers land and
the gesture becomes a ruler (L1 can be let go once they are down). Without L1 two fingers always
draw the integration window, whichever tab is showing. Each
finger is snapped to a peak — the tallest within a small radius of it, because the peak worth
measuring is the one that stands out — and the controller window draws the spectrum across the same
range as the touchpad, with the two peaks marked. The distance is named when it matches, within the
run's centroid tolerance (MS1 on Isotopes, MS2 on MS/MS):

- the ¹³C spacing at charge 1 to 4 (1.00335/z), which reads a charge state off an envelope;
- the common neutral losses — H₂O, NH₃, CO, CO₂, HCOOH, phosphocholine (183.066),
  phosphoethanolamine (141.019), serine (87.032), phosphoserine (185.009), inositol phosphate + NH₃
  (277.056), hexose, deoxyhexose, glycerol — and CH₂, C₂H₄ and H₂ along a chain;
- the differences between the usual adducts: Na/H, K/H, K/Na, NH₄/H, Cl⁻ and formate against
  deprotonation.

The error is given in mDa and in ppm of the heavier ion. Clicking the touchpad writes the reading to
the status line.

## When it does not respond

- **The window says SDL2 was not found** — `brew install sdl2`, or point `MILX_SDL2_PATH` at
  `libSDL2-2.0.0.dylib` ([[environment-variables]]).
- **Buttons work but nothing vibrates over Bluetooth** — SDL needs 2.0.18 or later for the
  DualSense's wireless rumble; update it, or use the cable.
- **Nothing happens at all** — the controller only acts while MIL-X is the active application, and
  review mode only with a result loaded in Analytics. The strip at the foot of the window says which
  mode it is in.
- **To keep it off** — untick *Use the controller* in its window, or start with `MILX_GAMEPAD=0`.
