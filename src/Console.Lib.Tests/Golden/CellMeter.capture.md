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

The marker's cell is the fill's edge cell here, so its background is the track mixed toward the fill by the eighths covered (the flip between fill and track at 4/8 is Sgr16's half rule).

### dark palette, fill covers 4/8 of the marker's cell

```
█████┃
```

| pair | ink | background | ratio | threshold |
|---|---|---|---|---|
| fill against track | #d97757 | #3a3a4c | 3.56 | 3.0 |
| marker with 4/8 of its cell filled | #ffffff | #8a5852 | 5.84 | 3.0 |

### dark palette, fill covers 3/8 of the marker's cell

```
█████┃
```

| pair | ink | background | ratio | threshold |
|---|---|---|---|---|
| fill against track | #d97757 | #3a3a4c | 3.56 | 3.0 |
| marker with 3/8 of its cell filled | #ffffff | #765150 | 6.86 | 3.0 |

### light palette, fill covers 4/8 of the marker's cell

```
█████┃
```

| pair | ink | background | ratio | threshold |
|---|---|---|---|---|
| fill against track | #c4502f | #dcdce4 | 3.40 | 3.0 |
| marker with 4/8 of its cell filled | #1a1a1a | #d0968a | 6.97 | 3.0 |

### light palette, fill covers 3/8 of the marker's cell

```
█████┃
```

| pair | ink | background | ratio | threshold |
|---|---|---|---|---|
| fill against track | #c4502f | #dcdce4 | 3.40 | 3.0 |
| marker with 3/8 of its cell filled | #1a1a1a | #d3a8a0 | 8.19 | 3.0 |

## Labels (#130)

The value written inside the bar, on the fill, across the fill's edge and on the track at 0 %, at 12 and 40 cells, in Sgr16 and TrueColor, in a dark and a light palette (background track). Each label cell's text colour is listed against what lies under it.

### 12 cells, Sgr16, dark palette

```
62%█┃██▌
10%
0%
```

| label cell | ink | background | ratio | threshold |
|---|---|---|---|---|
| on the fill: '6' on the fill | #000000 | #55ff55 | 15.82 | 4.5 |
| on the fill: '2' on the fill | #000000 | #55ff55 | 15.82 | 4.5 |
| on the fill: '%' on the fill | #000000 | #55ff55 | 15.82 | 4.5 |
| straddling the edge: '1' on the fill | #000000 | #55ff55 | 15.82 | 4.5 |
| straddling the edge: '0' on the track | #ffffff | #0000aa | 13.29 | 4.5 |
| straddling the edge: '%' on the track | #ffffff | #0000aa | 13.29 | 4.5 |
| on the track at 0 %: '0' on the track | #ffffff | #0000aa | 13.29 | 4.5 |
| on the track at 0 %: '%' on the track | #ffffff | #0000aa | 13.29 | 4.5 |

### 12 cells, Sgr16, light palette

```
62%█┃██▌
10%
0%
```

| label cell | ink | background | ratio | threshold |
|---|---|---|---|---|
| on the fill: '6' on the fill | #ffffff | #0000aa | 13.29 | 4.5 |
| on the fill: '2' on the fill | #ffffff | #0000aa | 13.29 | 4.5 |
| on the fill: '%' on the fill | #ffffff | #0000aa | 13.29 | 4.5 |
| straddling the edge: '1' on the fill | #ffffff | #0000aa | 13.29 | 4.5 |
| straddling the edge: '0' on the track | #000000 | #aaaaaa | 9.04 | 4.5 |
| straddling the edge: '%' on the track | #000000 | #aaaaaa | 9.04 | 4.5 |
| on the track at 0 %: '0' on the track | #000000 | #aaaaaa | 9.04 | 4.5 |
| on the track at 0 %: '%' on the track | #000000 | #aaaaaa | 9.04 | 4.5 |

### 12 cells, TrueColor, dark palette

```
62%█┃██▌
10%
0%
```

| label cell | ink | background | ratio | threshold |
|---|---|---|---|---|
| on the fill: '6' on the fill | #000000 | #d97757 | 6.73 | 4.5 |
| on the fill: '2' on the fill | #000000 | #d97757 | 6.73 | 4.5 |
| on the fill: '%' on the fill | #000000 | #d97757 | 6.73 | 4.5 |
| straddling the edge: '1' on the fill | #000000 | #d97757 | 6.73 | 4.5 |
| straddling the edge: '0' on the track mixed 2/8 toward the fill | #f2f2f2 | #62494f | 7.26 | 4.5 |
| straddling the edge: '%' on the track | #f2f2f2 | #3a3a4c | 9.93 | 4.5 |
| on the track at 0 %: '0' on the track | #f2f2f2 | #3a3a4c | 9.93 | 4.5 |
| on the track at 0 %: '%' on the track | #f2f2f2 | #3a3a4c | 9.93 | 4.5 |

### 12 cells, TrueColor, light palette

```
62%█┃██▌
10%
0%
```

| label cell | ink | background | ratio | threshold |
|---|---|---|---|---|
| on the fill: '6' on the fill | #ffffff | #c4502f | 4.63 | 4.5 |
| on the fill: '2' on the fill | #ffffff | #c4502f | 4.63 | 4.5 |
| on the fill: '%' on the fill | #ffffff | #c4502f | 4.63 | 4.5 |
| straddling the edge: '1' on the fill | #ffffff | #c4502f | 4.63 | 4.5 |
| straddling the edge: '0' on the track mixed 2/8 toward the fill | #1a1a1a | #d6b9b7 | 9.52 | 4.5 |
| straddling the edge: '%' on the track | #1a1a1a | #dcdce4 | 12.76 | 4.5 |
| on the track at 0 %: '0' on the track | #1a1a1a | #dcdce4 | 12.76 | 4.5 |
| on the track at 0 %: '%' on the track | #1a1a1a | #dcdce4 | 12.76 | 4.5 |

### 40 cells, Sgr16, dark palette

```
62%█████████████┃███████▊
3%
0%
```

| label cell | ink | background | ratio | threshold |
|---|---|---|---|---|
| on the fill: '6' on the fill | #000000 | #55ff55 | 15.82 | 4.5 |
| on the fill: '2' on the fill | #000000 | #55ff55 | 15.82 | 4.5 |
| on the fill: '%' on the fill | #000000 | #55ff55 | 15.82 | 4.5 |
| straddling the edge: '3' on the fill | #000000 | #55ff55 | 15.82 | 4.5 |
| straddling the edge: '%' on the track | #ffffff | #0000aa | 13.29 | 4.5 |
| on the track at 0 %: '0' on the track | #ffffff | #0000aa | 13.29 | 4.5 |
| on the track at 0 %: '%' on the track | #ffffff | #0000aa | 13.29 | 4.5 |

### 40 cells, Sgr16, light palette

```
62%█████████████┃███████▊
3%
0%
```

| label cell | ink | background | ratio | threshold |
|---|---|---|---|---|
| on the fill: '6' on the fill | #ffffff | #0000aa | 13.29 | 4.5 |
| on the fill: '2' on the fill | #ffffff | #0000aa | 13.29 | 4.5 |
| on the fill: '%' on the fill | #ffffff | #0000aa | 13.29 | 4.5 |
| straddling the edge: '3' on the fill | #ffffff | #0000aa | 13.29 | 4.5 |
| straddling the edge: '%' on the track | #000000 | #aaaaaa | 9.04 | 4.5 |
| on the track at 0 %: '0' on the track | #000000 | #aaaaaa | 9.04 | 4.5 |
| on the track at 0 %: '%' on the track | #000000 | #aaaaaa | 9.04 | 4.5 |

### 40 cells, TrueColor, dark palette

```
62%█████████████┃███████▊
3%
0%
```

| label cell | ink | background | ratio | threshold |
|---|---|---|---|---|
| on the fill: '6' on the fill | #000000 | #d97757 | 6.73 | 4.5 |
| on the fill: '2' on the fill | #000000 | #d97757 | 6.73 | 4.5 |
| on the fill: '%' on the fill | #000000 | #d97757 | 6.73 | 4.5 |
| straddling the edge: '3' on the fill | #000000 | #d97757 | 6.73 | 4.5 |
| straddling the edge: '%' on the track mixed 2/8 toward the fill | #f2f2f2 | #62494f | 7.26 | 4.5 |
| on the track at 0 %: '0' on the track | #f2f2f2 | #3a3a4c | 9.93 | 4.5 |
| on the track at 0 %: '%' on the track | #f2f2f2 | #3a3a4c | 9.93 | 4.5 |

### 40 cells, TrueColor, light palette

```
62%█████████████┃███████▊
3%
0%
```

| label cell | ink | background | ratio | threshold |
|---|---|---|---|---|
| on the fill: '6' on the fill | #ffffff | #c4502f | 4.63 | 4.5 |
| on the fill: '2' on the fill | #ffffff | #c4502f | 4.63 | 4.5 |
| on the fill: '%' on the fill | #ffffff | #c4502f | 4.63 | 4.5 |
| straddling the edge: '3' on the fill | #ffffff | #c4502f | 4.63 | 4.5 |
| straddling the edge: '%' on the track mixed 2/8 toward the fill | #1a1a1a | #d6b9b7 | 9.52 | 4.5 |
| on the track at 0 %: '0' on the track | #1a1a1a | #dcdce4 | 12.76 | 4.5 |
| on the track at 0 %: '%' on the track | #1a1a1a | #dcdce4 | 12.76 | 4.5 |

## Shade track (5.50)

The status line's usage bars, 10 cells: ░ track in the fill's own colour on the terminal's background. A label cell on the fill is judged at 4.5:1; one on the track takes the track's colour on a background the terminal chooses, so it is listed against the palette's screen colour and not judged.

### Sgr16, dark palette

```
┃░4%░░░░░░
██▒25%┃░░░
62%█┃█░░░░
97%█████┃▓
```

| label cell | ink | background | ratio | threshold |
|---|---|---|---|---|
| 4 %, marker in the first cell: '4' on the terminal's background (the palette's screen) | #55ff55 | #000000 | 15.82 | not judged |
| 4 %, marker in the first cell: '%' on the terminal's background (the palette's screen) | #55ff55 | #000000 | 15.82 | not judged |
| 25 %, marker in the 7th cell: '2' on the terminal's background (the palette's screen) | #55ff55 | #000000 | 15.82 | not judged |
| 25 %, marker in the 7th cell: '5' on the terminal's background (the palette's screen) | #55ff55 | #000000 | 15.82 | not judged |
| 25 %, marker in the 7th cell: '%' on the terminal's background (the palette's screen) | #55ff55 | #000000 | 15.82 | not judged |
| 62 %, marker on the fill: '6' on the fill | #000000 | #55ff55 | 15.82 | 4.5 |
| 62 %, marker on the fill: '2' on the fill | #000000 | #55ff55 | 15.82 | 4.5 |
| 62 %, marker on the fill: '%' on the fill | #000000 | #55ff55 | 15.82 | 4.5 |
| 97 %, marker on the fill: '9' on the fill | #000000 | #55ff55 | 15.82 | 4.5 |
| 97 %, marker on the fill: '7' on the fill | #000000 | #55ff55 | 15.82 | 4.5 |
| 97 %, marker on the fill: '%' on the fill | #000000 | #55ff55 | 15.82 | 4.5 |

| marker on the fill | ink | background | ratio | colour |
|---|---|---|---|---|
| 4 %, marker in the first cell | #ffffff | #55ff55 | 1.33 | next best: the caller's #ffffff is 1.33, under 3:1, so the most contrasting that is not the label's colour |
| 62 %, marker on the fill | #ffffff | #55ff55 | 1.33 | next best: the caller's #ffffff is 1.33, under 3:1, so the most contrasting that is not the label's colour |
| 97 %, marker on the fill | #ffffff | #55ff55 | 1.33 | next best: the caller's #ffffff is 1.33, under 3:1, so the most contrasting that is not the label's colour |

### Sgr16, light palette

```
┃░4%░░░░░░
██▒25%┃░░░
62%█┃█░░░░
97%█████┃▓
```

| label cell | ink | background | ratio | threshold |
|---|---|---|---|---|
| 4 %, marker in the first cell: '4' on the terminal's background (the palette's screen) | #0000aa | #ffffff | 13.29 | not judged |
| 4 %, marker in the first cell: '%' on the terminal's background (the palette's screen) | #0000aa | #ffffff | 13.29 | not judged |
| 25 %, marker in the 7th cell: '2' on the terminal's background (the palette's screen) | #0000aa | #ffffff | 13.29 | not judged |
| 25 %, marker in the 7th cell: '5' on the terminal's background (the palette's screen) | #0000aa | #ffffff | 13.29 | not judged |
| 25 %, marker in the 7th cell: '%' on the terminal's background (the palette's screen) | #0000aa | #ffffff | 13.29 | not judged |
| 62 %, marker on the fill: '6' on the fill | #ffffff | #0000aa | 13.29 | 4.5 |
| 62 %, marker on the fill: '2' on the fill | #ffffff | #0000aa | 13.29 | 4.5 |
| 62 %, marker on the fill: '%' on the fill | #ffffff | #0000aa | 13.29 | 4.5 |
| 97 %, marker on the fill: '9' on the fill | #ffffff | #0000aa | 13.29 | 4.5 |
| 97 %, marker on the fill: '7' on the fill | #ffffff | #0000aa | 13.29 | 4.5 |
| 97 %, marker on the fill: '%' on the fill | #ffffff | #0000aa | 13.29 | 4.5 |

| marker on the fill | ink | background | ratio | colour |
|---|---|---|---|---|
| 4 %, marker in the first cell | #000000 | #0000aa | 1.58 | next best: the caller's #000000 is 1.58, under 3:1, so the most contrasting that is not the label's colour |
| 62 %, marker on the fill | #000000 | #0000aa | 1.58 | next best: the caller's #000000 is 1.58, under 3:1, so the most contrasting that is not the label's colour |
| 97 %, marker on the fill | #000000 | #0000aa | 1.58 | next best: the caller's #000000 is 1.58, under 3:1, so the most contrasting that is not the label's colour |

### TrueColor, dark palette

```
┃░4%░░░░░░
██▒25%┃░░░
62%█┃█░░░░
97%█████┃▓
```

| label cell | ink | background | ratio | threshold |
|---|---|---|---|---|
| 4 %, marker in the first cell: '4' on the terminal's background (the palette's screen) | #d97757 | #1e1e2e | 5.25 | not judged |
| 4 %, marker in the first cell: '%' on the terminal's background (the palette's screen) | #d97757 | #1e1e2e | 5.25 | not judged |
| 25 %, marker in the 7th cell: '2' on the terminal's background (the palette's screen) | #d97757 | #1e1e2e | 5.25 | not judged |
| 25 %, marker in the 7th cell: '5' on the terminal's background (the palette's screen) | #d97757 | #1e1e2e | 5.25 | not judged |
| 25 %, marker in the 7th cell: '%' on the terminal's background (the palette's screen) | #d97757 | #1e1e2e | 5.25 | not judged |
| 62 %, marker on the fill: '6' on the fill | #000000 | #d97757 | 6.73 | 4.5 |
| 62 %, marker on the fill: '2' on the fill | #000000 | #d97757 | 6.73 | 4.5 |
| 62 %, marker on the fill: '%' on the fill | #000000 | #d97757 | 6.73 | 4.5 |
| 97 %, marker on the fill: '9' on the fill | #000000 | #d97757 | 6.73 | 4.5 |
| 97 %, marker on the fill: '7' on the fill | #000000 | #d97757 | 6.73 | 4.5 |
| 97 %, marker on the fill: '%' on the fill | #000000 | #d97757 | 6.73 | 4.5 |

| marker on the fill | ink | background | ratio | colour |
|---|---|---|---|---|
| 4 %, marker in the first cell | #ffffff | #d97757 | 3.12 | the caller's, 3:1 met |
| 62 %, marker on the fill | #ffffff | #d97757 | 3.12 | the caller's, 3:1 met |
| 97 %, marker on the fill | #ffffff | #d97757 | 3.12 | the caller's, 3:1 met |

### TrueColor, light palette

```
┃░4%░░░░░░
██▒25%┃░░░
62%█┃█░░░░
97%█████┃▓
```

| label cell | ink | background | ratio | threshold |
|---|---|---|---|---|
| 4 %, marker in the first cell: '4' on the terminal's background (the palette's screen) | #c4502f | #fafafa | 4.44 | not judged |
| 4 %, marker in the first cell: '%' on the terminal's background (the palette's screen) | #c4502f | #fafafa | 4.44 | not judged |
| 25 %, marker in the 7th cell: '2' on the terminal's background (the palette's screen) | #c4502f | #fafafa | 4.44 | not judged |
| 25 %, marker in the 7th cell: '5' on the terminal's background (the palette's screen) | #c4502f | #fafafa | 4.44 | not judged |
| 25 %, marker in the 7th cell: '%' on the terminal's background (the palette's screen) | #c4502f | #fafafa | 4.44 | not judged |
| 62 %, marker on the fill: '6' on the fill | #ffffff | #c4502f | 4.63 | 4.5 |
| 62 %, marker on the fill: '2' on the fill | #ffffff | #c4502f | 4.63 | 4.5 |
| 62 %, marker on the fill: '%' on the fill | #ffffff | #c4502f | 4.63 | 4.5 |
| 97 %, marker on the fill: '9' on the fill | #ffffff | #c4502f | 4.63 | 4.5 |
| 97 %, marker on the fill: '7' on the fill | #ffffff | #c4502f | 4.63 | 4.5 |
| 97 %, marker on the fill: '%' on the fill | #ffffff | #c4502f | 4.63 | 4.5 |

| marker on the fill | ink | background | ratio | colour |
|---|---|---|---|---|
| 4 %, marker in the first cell | #1a1a1a | #c4502f | 3.76 | the caller's, 3:1 met |
| 62 %, marker on the fill | #1a1a1a | #c4502f | 3.76 | the caller's, 3:1 met |
| 97 %, marker on the fill | #1a1a1a | #c4502f | 3.76 | the caller's, 3:1 met |

## Edge mix (7.1, #154)

10 cells, TrueColor, background track. The cell on the fill's edge takes the track mixed toward the fill by the eighths covered, so 22 % and 12 % no longer read as two cells and one; each case lists its edge cell. A label is judged at 4.5:1, a marker at 3:1.

### dark palette

```
3%
7%
12%
15%
18%
22%
26%
29%
47%█┃
```

| case | edge cell | glyph | ink | background | ratio | threshold |
|---|---|---|---|---|---|---|
| 3 % | 0 (the track mixed 2/8 toward the fill) | 3 | #f2f2f2 | #62494f | 7.26 | 4.5 |
| 7 % | 0 (the track mixed 6/8 toward the fill) | 7 | #000000 | #b16854 | 4.98 | 4.5 |
| 12 % | 1 (the track mixed 2/8 toward the fill) | 2 | #f2f2f2 | #62494f | 7.26 | 4.5 |
| 15 % | 1 (the track mixed 4/8 toward the fill) | 5 | #f2f2f2 | #8a5852 | 5.21 | 4.5 |
| 18 % | 1 (the track mixed 6/8 toward the fill) | 8 | #000000 | #b16854 | 4.98 | 4.5 |
| 22 % | 2 (the track mixed 2/8 toward the fill) | % | #f2f2f2 | #62494f | 7.26 | 4.5 |
| 26 % | 2 (the track mixed 5/8 toward the fill) | % | #ffffff | #9d6053 | 4.96 | 4.5 |
| 29 % | 2 (the track mixed 7/8 toward the fill) | % | #000000 | #c56f56 | 5.78 | 4.5 |
| 47 %, pace at 45 % | 4 (the track mixed 6/8 toward the fill) | ┃ | #ffffff | #b16854 | 4.22 | 3.0 |

### light palette

```
3%
7%
12%
15%
18%
22%
26%
29%
47%█┃
```

| case | edge cell | glyph | ink | background | ratio | threshold |
|---|---|---|---|---|---|---|
| 3 % | 0 (the track mixed 2/8 toward the fill) | 3 | #1a1a1a | #d6b9b7 | 9.52 | 4.5 |
| 7 % | 0 (the track mixed 6/8 toward the fill) | 7 | #1a1a1a | #ca735c | 5.07 | 4.5 |
| 12 % | 1 (the track mixed 2/8 toward the fill) | 2 | #1a1a1a | #d6b9b7 | 9.52 | 4.5 |
| 15 % | 1 (the track mixed 4/8 toward the fill) | 5 | #1a1a1a | #d0968a | 6.97 | 4.5 |
| 18 % | 1 (the track mixed 6/8 toward the fill) | 8 | #1a1a1a | #ca735c | 5.07 | 4.5 |
| 22 % | 2 (the track mixed 2/8 toward the fill) | % | #1a1a1a | #d6b9b7 | 9.52 | 4.5 |
| 26 % | 2 (the track mixed 5/8 toward the fill) | % | #1a1a1a | #cd8473 | 5.92 | 4.5 |
| 29 % | 2 (the track mixed 7/8 toward the fill) | % | #000000 | #c76246 | 5.26 | 4.5 |
| 47 %, pace at 45 % | 4 (the track mixed 6/8 toward the fill) | ┃ | #1a1a1a | #ca735c | 5.07 | 3.0 |
