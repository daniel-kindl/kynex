---
name: Kynex website
description: A stack of posters in the look of the Kynex films.
# Each value comes from src/styles/global.css.
colors:
  ink: '#0B0D11'
  ink-raised: '#252D36'
  paper: '#F1EEE7'
  blue: '#6FA8FF'
  yellow: '#FFD94A'
  white: '#F2F5F8'
  note: '#55575A'
# Type.
typography:
  display:
    fontFamily: 'Inter, sans-serif'
    fontWeight: 800
    letterSpacing: -0.05em
    lineHeight: 0.94
  # Text.
  body:
    fontFamily: 'Inter, sans-serif'
    fontSize: 18px
    fontWeight: 500
---

# Design of the website

This file is only for the website. The app follows the [app design](../DESIGN.md).
The website looks different on purpose: visitors come from the films and must recognize them.

## Panels

- The page is a stack of full-width panels in yellow, blue, paper and ink. Two panels next to each other never have the same color.
- Text is ink on yellow, blue and paper. It is white on ink.
- The order follows the film: the question, the answer, one tap, the rest, twelve weeks later.

## Type

- A headline is Inter at weight 800 and fills the width that it can. It stands alone, with no supporting sentence.
- The last dot of a headline on paper or ink is blue. That dot is the thread of the films.
- Plain facts are in the feature list and the install steps only.

## Phones

- Show real screens of the latest release, with demo data. Never draw a screen.
- A phone is tilted or cut off by its panel. The frame and the shadow come from the films.

## Motion

- The first panel plays once: the words arrive, the guesses are struck out and the phone comes in.
- Two of the other phones drift with the scroll. Nothing moves with reduced motion.

## Decision log

- 2026-12-26, approved: the look of the films, with no interactive logger (prototype C).
- 2026-12-26, rejected: the dark look of the app with a working set logger beside the headline (prototype A).
- 2026-12-26, rejected: the dark look with a very large weight as the logger and a chart (prototype B).
