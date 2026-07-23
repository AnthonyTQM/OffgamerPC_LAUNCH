import re

def analyze_css(file_path):
    with open(file_path, 'r', encoding='utf-8') as f:
        content = f.read()

    # Let's clean up comments to avoid false positives
    content_clean = re.sub(r'/\*.*?\*/', '', content, flags=re.DOTALL)
    
    # We want to find selectors. In CSS, selectors are followed by { ... }
    # A simple way to find selectors is to split by { and } or find patterns.
    # Let's find all blocks: selectors { rules }
    # Since CSS can be nested or have media queries, let's be careful.
    # But a simple regex/parser can find all selectors:
    
    # Let's find all matches of selectors containing '[data-theme="ps5"]'
    # We can search for lines containing '[data-theme="ps5"]' and see the full selector.
    # Let's extract selector blocks.
    
    # Split content by '{' and track the text before it.
    # This is a basic CSS selector parser.
    pos = 0
    selectors_found = []
    
    # Let's tokenize or scan the clean CSS content
    # We'll split by '{' and '}'
    # But wait, media queries have double braces: @media ... { selector { ... } }
    # Let's write a simple brace tracker to extract selectors.
    
    current_selector = ""
    brace_depth = 0
    selector_start = 0
    
    i = 0
    n = len(content_clean)
    while i < n:
        char = content_clean[i]
        if char == '{':
            if brace_depth == 0:
                # We found a selector!
                sel = content_clean[selector_start:i].strip()
                # Clean up any media query prefix if we are inside a media query, 
                # but brace_depth is 0 here, so this is the top level selector or media query.
                if sel.startswith('@'):
                    # It's a media query or import, etc.
                    pass
                else:
                    current_selector = sel
            brace_depth += 1
        elif char == '}':
            brace_depth -= 1
            if brace_depth == 0:
                selector_start = i + 1
        elif brace_depth == 1:
            # We are inside a media query or a normal rule. 
            # If we are at depth 1, the text before the next '{' (if depth goes to 2) is a selector.
            pass
        i += 1

    # Let's do a regex search for any selector text containing [data-theme="ps5"]
    # We can match all CSS rules. A CSS rule is roughly: selector { declarations }
    # Let's write a robust regex that finds selectors:
    # Match non-brace characters, then '{', then balanced braces, or just matching '{' and '}'
    # We can find all blocks of: [^{}]* \{ [^{}]* \}
    # Or recursively match balanced braces:
    
    # Let's write a scanner that extracts all selectors and their rules.
    blocks = []
    stack = []
    for match in re.finditer(r'\{|\}', content_clean):
        char = match.group()
        idx = match.start()
        if char == '{':
            stack.append(idx)
        elif char == '}':
            if stack:
                start_idx = stack.pop()
                if len(stack) == 0:
                    # Top-level block
                    selector_part = content_clean[max(0, start_idx-200):start_idx]
                    # Find the actual selector start. Usually it's after the previous '}' or at the start of file
                    prev_close = content_clean.rfind('}', 0, start_idx)
                    prev_open = content_clean.rfind('{', 0, start_idx)
                    actual_start = max(prev_close, prev_open) + 1
                    selector = content_clean[actual_start:start_idx].strip()
                    rule_content = content_clean[start_idx+1:idx].strip()
                    blocks.append((selector, rule_content))
                elif len(stack) == 1:
                    # Inside a media query
                    parent_start_idx = stack[0]
                    prev_close = content_clean.rfind('}', 0, start_idx)
                    prev_open = content_clean.rfind('{', 0, start_idx)
                    actual_start = max(prev_close, prev_open, parent_start_idx) + 1
                    selector = content_clean[actual_start:start_idx].strip()
                    rule_content = content_clean[start_idx+1:idx].strip()
                    blocks.append((selector, rule_content))
                    
    ps5_blocks = []
    for selector, rule in blocks:
        if '[data-theme="ps5"]' in selector:
            ps5_blocks.append((selector, rule))
            
    print(f"Total PS5 selectors found: {len(ps5_blocks)}")
    for sel, rule in ps5_blocks:
        print(f"SELECTOR: {sel}")
        print(f"RULE:\n{rule}\n" + "-"*40)

if __name__ == "__main__":
    analyze_css("wwwroot/style.css")
