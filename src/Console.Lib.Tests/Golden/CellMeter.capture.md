# CellMeter and CellGauge capture

Claude Code's /usage screen (two meters, number beside, caption below) and TianWen's Az/Alt gauge rows, painted by `CellMeterCaptureTests`. Each section is one width x colour mode x caption; the table lists the colours the buffer recorded and their WCAG contrast ratio.

## 40 cells, Sgr16, short caption

```
█████████▉      ┃              33% used
Resets 10:50am (Australia/Sydney) · 2h …
████████████┃█████▋            62% used
Resets 10:50am (Australia/Sydney) · 2h …
Az  [─────────────┼────█───────] +12.0'
Alt [────────────█┼────────────] -3.0'
```

| pair | ink | background | ratio | threshold |
|---|---|---|---|---|
| session fill against track | #55ff55 | #0000aa | 10.01 | 3.0 |
| session marker on the track | #ffffff | #0000aa | 13.29 | 3.0 |
| week fill against track | #55ff55 | #0000aa | 10.01 | 3.0 |
| week marker on the fill | #0000aa | #55ff55 | 10.01 | 3.0 |
| az needle against its track | #ffff55 | #000000 | 19.69 | 3.0 |
| az centre tick against its background | #ffffff | #000000 | 21.00 | 3.0 |
| az track line against its background | #aaaaaa | #000000 | 9.04 | 3.0 |
| alt needle against its track | #55ff55 | #000000 | 15.82 | 3.0 |
| alt centre tick against its background | #ffffff | #000000 | 21.00 | 3.0 |
| alt track line against its background | #aaaaaa | #000000 | 9.04 | 3.0 |
| session number (row 0) | #ffffff | #000000 | 21.00 | 4.5 |
| session caption (row 1) | #aaaaaa | #000000 | 9.04 | 4.5 |
| week number (row 2) | #ffffff | #000000 | 21.00 | 4.5 |
| week caption (row 3) | #aaaaaa | #000000 | 9.04 | 4.5 |
| gauge label and number (row 4) | #ffffff | #000000 | 21.00 | 4.5 |
| gauge label and number (row 5) | #ffffff | #000000 | 21.00 | 4.5 |

## 40 cells, Sgr16, long caption

```
█████████▉      ┃              33% used
Resets 10:50am (Australia/Sydney) · 2h …
████████████┃█████▋            62% used
Resets 10:50am (Australia/Sydney) · 2h …
Az  [─────────────┼────█───────] +12.0'
Alt [────────────█┼────────────] -3.0'
```

| pair | ink | background | ratio | threshold |
|---|---|---|---|---|
| session fill against track | #55ff55 | #0000aa | 10.01 | 3.0 |
| session marker on the track | #ffffff | #0000aa | 13.29 | 3.0 |
| week fill against track | #55ff55 | #0000aa | 10.01 | 3.0 |
| week marker on the fill | #0000aa | #55ff55 | 10.01 | 3.0 |
| az needle against its track | #ffff55 | #000000 | 19.69 | 3.0 |
| az centre tick against its background | #ffffff | #000000 | 21.00 | 3.0 |
| az track line against its background | #aaaaaa | #000000 | 9.04 | 3.0 |
| alt needle against its track | #55ff55 | #000000 | 15.82 | 3.0 |
| alt centre tick against its background | #ffffff | #000000 | 21.00 | 3.0 |
| alt track line against its background | #aaaaaa | #000000 | 9.04 | 3.0 |
| session number (row 0) | #ffffff | #000000 | 21.00 | 4.5 |
| session caption (row 1) | #aaaaaa | #000000 | 9.04 | 4.5 |
| week number (row 2) | #ffffff | #000000 | 21.00 | 4.5 |
| week caption (row 3) | #aaaaaa | #000000 | 9.04 | 4.5 |
| gauge label and number (row 4) | #ffffff | #000000 | 21.00 | 4.5 |
| gauge label and number (row 5) | #ffffff | #000000 | 21.00 | 4.5 |

## 40 cells, TrueColor, short caption

```
█████████▉      ┃              33% used
Resets 10:50am (Australia/Sydney) · 2h …
████████████┃█████▋            62% used
Resets 10:50am (Australia/Sydney) · 2h …
Az  [─────────────┼────█───────] +12.0'
Alt [────────────█┼────────────] -3.0'
```

| pair | ink | background | ratio | threshold |
|---|---|---|---|---|
| session fill against track | #d97757 | #3a3a4c | 3.56 | 3.0 |
| session marker on the track | #ffffff | #3a3a4c | 11.11 | 3.0 |
| week fill against track | #d97757 | #3a3a4c | 3.56 | 3.0 |
| week marker on the fill | #ffffff | #d97757 | 3.12 | 3.0 |
| az needle against its track | #f0c050 | #1e1e2e | 9.65 | 3.0 |
| az centre tick against its background | #d0d0dc | #1e1e2e | 10.73 | 3.0 |
| az track line against its background | #8a8a9c | #1e1e2e | 4.84 | 3.0 |
| alt needle against its track | #6cd07e | #1e1e2e | 8.56 | 3.0 |
| alt centre tick against its background | #d0d0dc | #1e1e2e | 10.73 | 3.0 |
| alt track line against its background | #8a8a9c | #1e1e2e | 4.84 | 3.0 |
| session number (row 0) | #f2f2f2 | #1e1e2e | 14.65 | 4.5 |
| session caption (row 1) | #b8b8c4 | #1e1e2e | 8.35 | 4.5 |
| week number (row 2) | #f2f2f2 | #1e1e2e | 14.65 | 4.5 |
| week caption (row 3) | #b8b8c4 | #1e1e2e | 8.35 | 4.5 |
| gauge label and number (row 4) | #f2f2f2 | #1e1e2e | 14.65 | 4.5 |
| gauge label and number (row 5) | #f2f2f2 | #1e1e2e | 14.65 | 4.5 |

## 40 cells, TrueColor, long caption

```
█████████▉      ┃              33% used
Resets 10:50am (Australia/Sydney) · 2h …
████████████┃█████▋            62% used
Resets 10:50am (Australia/Sydney) · 2h …
Az  [─────────────┼────█───────] +12.0'
Alt [────────────█┼────────────] -3.0'
```

| pair | ink | background | ratio | threshold |
|---|---|---|---|---|
| session fill against track | #d97757 | #3a3a4c | 3.56 | 3.0 |
| session marker on the track | #ffffff | #3a3a4c | 11.11 | 3.0 |
| week fill against track | #d97757 | #3a3a4c | 3.56 | 3.0 |
| week marker on the fill | #ffffff | #d97757 | 3.12 | 3.0 |
| az needle against its track | #f0c050 | #1e1e2e | 9.65 | 3.0 |
| az centre tick against its background | #d0d0dc | #1e1e2e | 10.73 | 3.0 |
| az track line against its background | #8a8a9c | #1e1e2e | 4.84 | 3.0 |
| alt needle against its track | #6cd07e | #1e1e2e | 8.56 | 3.0 |
| alt centre tick against its background | #d0d0dc | #1e1e2e | 10.73 | 3.0 |
| alt track line against its background | #8a8a9c | #1e1e2e | 4.84 | 3.0 |
| session number (row 0) | #f2f2f2 | #1e1e2e | 14.65 | 4.5 |
| session caption (row 1) | #b8b8c4 | #1e1e2e | 8.35 | 4.5 |
| week number (row 2) | #f2f2f2 | #1e1e2e | 14.65 | 4.5 |
| week caption (row 3) | #b8b8c4 | #1e1e2e | 8.35 | 4.5 |
| gauge label and number (row 4) | #f2f2f2 | #1e1e2e | 14.65 | 4.5 |
| gauge label and number (row 5) | #f2f2f2 | #1e1e2e | 14.65 | 4.5 |

## 100 cells, Sgr16, short caption

```
█████████████████████████████▊                   ┃                                         33% used
Resets 10:50am (Australia/Sydney) · 2h 43m of 5h
████████████████████████████████████┃██████████████████▊                                   62% used
Resets 10:50am (Australia/Sydney) · 2h 43m of 5h
Az  [───────────────────────────────────────────┼────────────────█─────────────────────────] +12.0'
Alt [───────────────────────────────────────█───┼──────────────────────────────────────────] -3.0'
```

| pair | ink | background | ratio | threshold |
|---|---|---|---|---|
| session fill against track | #55ff55 | #0000aa | 10.01 | 3.0 |
| session marker on the track | #ffffff | #0000aa | 13.29 | 3.0 |
| week fill against track | #55ff55 | #0000aa | 10.01 | 3.0 |
| week marker on the fill | #0000aa | #55ff55 | 10.01 | 3.0 |
| az needle against its track | #ffff55 | #000000 | 19.69 | 3.0 |
| az centre tick against its background | #ffffff | #000000 | 21.00 | 3.0 |
| az track line against its background | #aaaaaa | #000000 | 9.04 | 3.0 |
| alt needle against its track | #55ff55 | #000000 | 15.82 | 3.0 |
| alt centre tick against its background | #ffffff | #000000 | 21.00 | 3.0 |
| alt track line against its background | #aaaaaa | #000000 | 9.04 | 3.0 |
| session number (row 0) | #ffffff | #000000 | 21.00 | 4.5 |
| session caption (row 1) | #aaaaaa | #000000 | 9.04 | 4.5 |
| week number (row 2) | #ffffff | #000000 | 21.00 | 4.5 |
| week caption (row 3) | #aaaaaa | #000000 | 9.04 | 4.5 |
| gauge label and number (row 4) | #ffffff | #000000 | 21.00 | 4.5 |
| gauge label and number (row 5) | #ffffff | #000000 | 21.00 | 4.5 |

## 100 cells, Sgr16, long caption

```
█████████████████████████████▊                   ┃                                         33% used
Resets 10:50am (Australia/Sydney) · 2h 43m of 5h · the marker is where an even burn would be by now…
████████████████████████████████████┃██████████████████▊                                   62% used
Resets 10:50am (Australia/Sydney) · 2h 43m of 5h · the marker is where an even burn would be by now…
Az  [───────────────────────────────────────────┼────────────────█─────────────────────────] +12.0'
Alt [───────────────────────────────────────█───┼──────────────────────────────────────────] -3.0'
```

| pair | ink | background | ratio | threshold |
|---|---|---|---|---|
| session fill against track | #55ff55 | #0000aa | 10.01 | 3.0 |
| session marker on the track | #ffffff | #0000aa | 13.29 | 3.0 |
| week fill against track | #55ff55 | #0000aa | 10.01 | 3.0 |
| week marker on the fill | #0000aa | #55ff55 | 10.01 | 3.0 |
| az needle against its track | #ffff55 | #000000 | 19.69 | 3.0 |
| az centre tick against its background | #ffffff | #000000 | 21.00 | 3.0 |
| az track line against its background | #aaaaaa | #000000 | 9.04 | 3.0 |
| alt needle against its track | #55ff55 | #000000 | 15.82 | 3.0 |
| alt centre tick against its background | #ffffff | #000000 | 21.00 | 3.0 |
| alt track line against its background | #aaaaaa | #000000 | 9.04 | 3.0 |
| session number (row 0) | #ffffff | #000000 | 21.00 | 4.5 |
| session caption (row 1) | #aaaaaa | #000000 | 9.04 | 4.5 |
| week number (row 2) | #ffffff | #000000 | 21.00 | 4.5 |
| week caption (row 3) | #aaaaaa | #000000 | 9.04 | 4.5 |
| gauge label and number (row 4) | #ffffff | #000000 | 21.00 | 4.5 |
| gauge label and number (row 5) | #ffffff | #000000 | 21.00 | 4.5 |

## 100 cells, TrueColor, short caption

```
█████████████████████████████▊                   ┃                                         33% used
Resets 10:50am (Australia/Sydney) · 2h 43m of 5h
████████████████████████████████████┃██████████████████▊                                   62% used
Resets 10:50am (Australia/Sydney) · 2h 43m of 5h
Az  [───────────────────────────────────────────┼────────────────█─────────────────────────] +12.0'
Alt [───────────────────────────────────────█───┼──────────────────────────────────────────] -3.0'
```

| pair | ink | background | ratio | threshold |
|---|---|---|---|---|
| session fill against track | #d97757 | #3a3a4c | 3.56 | 3.0 |
| session marker on the track | #ffffff | #3a3a4c | 11.11 | 3.0 |
| week fill against track | #d97757 | #3a3a4c | 3.56 | 3.0 |
| week marker on the fill | #ffffff | #d97757 | 3.12 | 3.0 |
| az needle against its track | #f0c050 | #1e1e2e | 9.65 | 3.0 |
| az centre tick against its background | #d0d0dc | #1e1e2e | 10.73 | 3.0 |
| az track line against its background | #8a8a9c | #1e1e2e | 4.84 | 3.0 |
| alt needle against its track | #6cd07e | #1e1e2e | 8.56 | 3.0 |
| alt centre tick against its background | #d0d0dc | #1e1e2e | 10.73 | 3.0 |
| alt track line against its background | #8a8a9c | #1e1e2e | 4.84 | 3.0 |
| session number (row 0) | #f2f2f2 | #1e1e2e | 14.65 | 4.5 |
| session caption (row 1) | #b8b8c4 | #1e1e2e | 8.35 | 4.5 |
| week number (row 2) | #f2f2f2 | #1e1e2e | 14.65 | 4.5 |
| week caption (row 3) | #b8b8c4 | #1e1e2e | 8.35 | 4.5 |
| gauge label and number (row 4) | #f2f2f2 | #1e1e2e | 14.65 | 4.5 |
| gauge label and number (row 5) | #f2f2f2 | #1e1e2e | 14.65 | 4.5 |

## 100 cells, TrueColor, long caption

```
█████████████████████████████▊                   ┃                                         33% used
Resets 10:50am (Australia/Sydney) · 2h 43m of 5h · the marker is where an even burn would be by now…
████████████████████████████████████┃██████████████████▊                                   62% used
Resets 10:50am (Australia/Sydney) · 2h 43m of 5h · the marker is where an even burn would be by now…
Az  [───────────────────────────────────────────┼────────────────█─────────────────────────] +12.0'
Alt [───────────────────────────────────────█───┼──────────────────────────────────────────] -3.0'
```

| pair | ink | background | ratio | threshold |
|---|---|---|---|---|
| session fill against track | #d97757 | #3a3a4c | 3.56 | 3.0 |
| session marker on the track | #ffffff | #3a3a4c | 11.11 | 3.0 |
| week fill against track | #d97757 | #3a3a4c | 3.56 | 3.0 |
| week marker on the fill | #ffffff | #d97757 | 3.12 | 3.0 |
| az needle against its track | #f0c050 | #1e1e2e | 9.65 | 3.0 |
| az centre tick against its background | #d0d0dc | #1e1e2e | 10.73 | 3.0 |
| az track line against its background | #8a8a9c | #1e1e2e | 4.84 | 3.0 |
| alt needle against its track | #6cd07e | #1e1e2e | 8.56 | 3.0 |
| alt centre tick against its background | #d0d0dc | #1e1e2e | 10.73 | 3.0 |
| alt track line against its background | #8a8a9c | #1e1e2e | 4.84 | 3.0 |
| session number (row 0) | #f2f2f2 | #1e1e2e | 14.65 | 4.5 |
| session caption (row 1) | #b8b8c4 | #1e1e2e | 8.35 | 4.5 |
| week number (row 2) | #f2f2f2 | #1e1e2e | 14.65 | 4.5 |
| week caption (row 3) | #b8b8c4 | #1e1e2e | 8.35 | 4.5 |
| gauge label and number (row 4) | #f2f2f2 | #1e1e2e | 14.65 | 4.5 |
| gauge label and number (row 5) | #f2f2f2 | #1e1e2e | 14.65 | 4.5 |

## Marker at the fill edge (10 cells, TrueColor)

### dark palette, fill covers 4/8 of the marker's cell

```
█████┃
```

| pair | ink | background | ratio | threshold |
|---|---|---|---|---|
| fill against track | #d97757 | #3a3a4c | 3.56 | 3.0 |
| marker with 4/8 of its cell filled | #ffffff | #d97757 | 3.12 | 3.0 |

### dark palette, fill covers 3/8 of the marker's cell

```
█████┃
```

| pair | ink | background | ratio | threshold |
|---|---|---|---|---|
| fill against track | #d97757 | #3a3a4c | 3.56 | 3.0 |
| marker with 3/8 of its cell filled | #ffffff | #3a3a4c | 11.11 | 3.0 |

### light palette, fill covers 4/8 of the marker's cell

```
█████┃
```

| pair | ink | background | ratio | threshold |
|---|---|---|---|---|
| fill against track | #c4502f | #dcdce4 | 3.40 | 3.0 |
| marker with 4/8 of its cell filled | #1a1a1a | #c4502f | 3.76 | 3.0 |

### light palette, fill covers 3/8 of the marker's cell

```
█████┃
```

| pair | ink | background | ratio | threshold |
|---|---|---|---|---|
| fill against track | #c4502f | #dcdce4 | 3.40 | 3.0 |
| marker with 3/8 of its cell filled | #1a1a1a | #dcdce4 | 12.76 | 3.0 |
