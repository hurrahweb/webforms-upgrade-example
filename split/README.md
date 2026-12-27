# The draw

These programs ran once, on 2026-12-27, in the private repo that holds all 873 journeys. They are here to be read. They do not
run in this repo, because the full set is not here.

- `draw.ts` puts similar journeys in groups and picks whole groups at random until 30% is reached. It repeats the draw until each
  role and each kind is close to 30%.
- `split.ts` writes the visible files, encrypts the hidden set and writes its hash and counts.
