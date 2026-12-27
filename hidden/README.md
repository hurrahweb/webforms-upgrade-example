# The hidden journeys

`hidden.json.age` holds 262 journeys and what the old app did in each. It was encrypted with [age](https://age-encryption.org)
for the key in `split/public-key.txt`.

With the private key, this must print the hash in `hidden.json.sha256`:

```bash
age -d -i key.txt hidden/hidden.json.age | shasum -a 256
```

`counts.json` shows how many journeys are hidden for each role, kind and area. The areas are uneven because the draw was
random and was made once. Similar journeys (the same steps with another role or other values) were always drawn together, so a
hidden journey has no near-copy among the visible ones.
