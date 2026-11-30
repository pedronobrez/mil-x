---
title: Reviewing with a game controller
section: Reviewing
order: 26
summary: A DualSense (or any SDL game controller) as a review instrument — the button map, the light bar coloured by confidence, the vibration, and the two touchpad gestures.
---

# Reviewing with a game controller

A review pass is a few thousand small decisions made with the eyes on the evidence. A game
controller keeps both hands still and the eyes on the screen: the verdict is under the right thumb,
navigation under the left, the retention view on the sticks and triggers, and the controller itself
reports back through its light bar and its vibration. MIL-X reads a PlayStation **DualSense** in
full — touchpad and both motors included — and any other controller SDL knows by the same button
positions.

The controller acts where the keyboard's review keys act: in the Analytics workspace, or with the
ion table in its own window (see [[review-tags]]). It is ignored while another application is in
front, so a controller left on the desk does not review anything behind a browser.

## Connecting it

Pair the DualSense with macOS once: hold **PS** and **Create** until the light bar flashes, then
pick it in System Settings ▸ Bluetooth. A USB-C cable works too and has the lower latency.

MIL-X reads controllers through **SDL2**, which it loads when it starts. Install it with
`brew install sdl2`; an application bundle built on a Mac that has it carries its own copy. Without
SDL2 everything else works as before and the controller window says what is missing. **View ▸ Game
controller (DualSense)…**, or **Options** on the controller, opens that window.

## The map

The controller window draws the controller with every button labelled, live: a pressed button
lights up, the sticks move, the fingers on the touchpad show, and holding L1 brings the second
layer forward. The labels come from the same table the controller is read with, so the picture
cannot describe a layout the controller does not have. It follows the manual's language.

| Control | Alone | With L1 held |
| --- | --- | --- |
| ✕ Cross | Confirm, next feature | Tag: low quality spectrum |
| ○ Circle | Misannotation, next feature | Tag: coelution |
| □ Square | Magnify the sample in focus | Tag: overannotation |
| △ Triangle | Re-integrate all samples with the window in the boxes | Re-integrate this sample only |
| D-pad → / ← | Next / previous feature (held: repeats) | |
| D-pad ↑ | Next unreviewed | |
| D-pad ↓ | Integration window back to the run's | Clear tags |
| R1 | Next evidence tab | Previous evidence tab |
| L3 / R3 | Reset the retention view / zoom to the peaks | |
| Create | Undo | Redo |
| Options | Show the map | Save review |
| Mute | Vibration on and off | |
| Touchpad click | Set the window / keep the measurement | |

L1 is a shift key and never acts on its own. The softer tags do not move on to the next feature:
they ask for a second look. **PS** is left alone because macOS opens Launchpad with it; turn that
off in System Settings ▸ Game Controllers if it gets in the way.

The analogue controls:

- **Left stick** — left and right pan the retention time of the peak panels, slowly near the
  centre and fast at the edge; up and down turn the pages of the panels.
- **Right stick** — up and down step through the features, faster the further it is pushed; left
  and right move the sample in focus.
- **L2 / R2** — zoom out and in; the pressure is the speed.

## The light bar: confidence, not the verdict

The light bar shows how much the selected feature's annotation deserves to be believed, from red
through amber to green. It does not show the tag you gave it: it is there to say where to look
before deciding. The controller window shows the number and its parts.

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

With the peak panels on screen, put two fingers on the touchpad. The touchpad's width stands for
the retention range the sample in focus shows, so the left finger is the window's start and the
right one its end, and a dashed window labelled *touchpad* follows them on every panel. A detent
marks each crossing of the run's own borders and of the apex. **Click** the touchpad to set the
window in the integrate strip; lifting the fingers without clicking cancels it. Then **△** applies
it to every sample, or **L1 + △** to the sample in focus — the same re-integration as
[[reintegration]], with the same definitions of height and area.

## Measuring Δm/z with two fingers

With the **MS/MS** or **Isotopes** evidence tab showing, the same gesture becomes a ruler. Each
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
- **Nothing happens at all** — the controller only acts in the Analytics workspace with a result
  loaded, and only while MIL-X is the active application.
- **To keep it off** — untick *Use the controller* in its window, or start with `MILX_GAMEPAD=0`.
