# Bunny pictures

The bunny companion can show hand-made pictures instead of the bunny drawn in code. Put PNG files in
the `Bunny\` folder at the repo root (the build copies them next to `Explorer2.exe`), or straight
into `bin\Release\net8.0-windows\Bunny\` to try them without a build. Restart Explorer2 to pick up
changes. With no `sit.png` there, the drawn-in-code bunny is used.

## Files

Every picture shows the bunny **facing right** (the app mirrors it for left), whole, from the side
or three-quarter view. Make all of them at the same resolution with the bunny at the same size:
the app trims each picture to the bunny and uses one scale for all, taken from `sit.png`.

| File | Pose | Needed? |
|------|------|---------|
| `sit.png` | sitting upright, calm, looking ahead | **required** |
| `sit-blink.png` | same as sit, eyes closed | recommended |
| `hop-1.png` ... `hop-4.png` | a hop: 1 crouched to push off, 2 pushing off, 3 fully stretched in the air, 4 landing | recommended |
| `alert-1.png` | standing on hind legs, ears straight up, front paws held up | recommended |
| `alert-blink.png` | same, eyes closed | optional |
| `sniff-1.png`, `sniff-2.png` | head forward and down, sniffing; 2 is the nose twitched up | optional |
| `groom-1.png`, `groom-2.png` | washing its face with both front paws; 1 paws low, 2 paws at the face | optional |
| `lookdown-1.png` | sitting at an edge, peering down over it | optional |
| `chin-1.png` | rubbing its chin on something in front of it | optional |
| `sleep-1.png`, `sleep-2.png` | curled up loaf, eyes closed, ears laid back; 2 is breathing in | optional |
| `pet-1.png`, `pet-2.png` | lying flat and blissful while its head is stroked; 2 is breathing in | optional (falls back to the sleep pictures) |

Missing poses fall back to `sit.png` (or `sit-blink.png` for sleep). Numbered frames play in order.

Transparent backgrounds are best. A picture on a plain flat background (white, or any single color)
also works: the app clears the color it finds in the corners wherever it touches the border. Keep
the background plain and different from the outline, with nothing else in the picture.

## Making them with an image AI

Image tools tend to change the character a little between pictures. To keep one bunny:

1. Generate the **character sheet** first and pick the one you like best.
2. Make every pose **from that picture**: in ChatGPT, upload it and ask for the pose ("same
   character, same style, now ..."); in Midjourney, add it as a character reference (`--cref <url>`
   with `--cw 100`); in Gemini, upload it with the pose prompt.
3. Use a square size (1024 x 1024) for every pose. If the tool can't do transparency, keep the plain
   pale-blue background (it keys out more cleanly than white around a white bunny), or remove it with a background remover.

The art direction is a warm hand-drawn animated-feature look, but an original character: don't name
a studio or film in the prompts (tools may refuse, and the result should be our own bunny).

### Character sheet

> Original cartoon character design: a small, round, fluffy baby bunny, cream-white fur with soft
> warm-gray shading, big glossy dark-brown eyes with bright highlights, pink inner ears, a tiny pink
> nose, a few fine whiskers, a puffy cotton-ball tail. Classic hand-drawn feature-animation style:
> soft rounded shapes, expressive appealing face, clean confident linework in warm brown (not black),
> gentle painterly cel shading, warm light from the top left. Full body, side three-quarter view
> facing right, sitting upright, calm and friendly. Plain flat pale-blue background, no ground, no shadow,
> no text, nothing else in the picture.

### Poses (use with the chosen picture as reference)

Start each with: *"Same character, same art style, same size and lighting, facing right, full body,
plain flat pale-blue background, no shadow, nothing else in the picture. Now:"*

- **sit-blink**: *the exact same sitting pose, eyes gently closed in a blink.*
- **hop-1**: *crouched low and compact, about to hop forward, ears swept back.*
- **hop-2**: *pushing off with the hind legs, body rising and lengthening, front paws reaching forward.*
- **hop-3**: *in mid-air, fully stretched out in a joyful leap, hind legs extended back, ears streaming back.*
- **hop-4**: *landing, front paws touching down first, hind legs coming forward under the body.*
- **alert-1**: *standing up tall on its hind legs, ears straight up, front paws held up at the chest, curious wide eyes.*
- **alert-blink**: *the same standing pose, eyes closed.*
- **sniff-1**: *sitting, stretching its head forward and down, sniffing curiously.*
- **sniff-2**: *the same, nose twitched slightly up, whiskers forward.*
- **groom-1**: *sitting, both front paws raised near its chin, about to wash its face.*
- **groom-2**: *sitting, washing its face with both front paws, eyes squeezed happily shut.*
- **lookdown-1**: *sitting, leaning forward and peering down over an edge below it.*
- **chin-1**: *leaning forward, rubbing its chin affectionately on something just in front of it (not shown).*
- **sleep-1**: *curled up into a round loaf, asleep, eyes closed, ears laid flat along its back.*
- **sleep-2**: *the same sleeping loaf, very slightly rounder, breathing in.*

Start with `sit`, `sit-blink`, `hop-1`...`hop-4` and `alert-1`. That already covers most of what the
bunny does; add the rest when those look right on screen.
