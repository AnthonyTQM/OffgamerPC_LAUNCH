import re

css_path = 'wwwroot/style.css'
with open(css_path, 'r', encoding='utf-8') as f:
    content = f.read()

# Let's search for blocks containing [data-theme="ps5"]
matches = re.finditer(r'\[data-theme="ps5"\][^{]*\{[^}]*\}', content)

print("Found PS5 blocks:")
count = 0
for match in matches:
    count += 1
    print(f"\n--- Match {count} ---")
    print(match.group(0))

print(f"\nTotal matches: {count}")
