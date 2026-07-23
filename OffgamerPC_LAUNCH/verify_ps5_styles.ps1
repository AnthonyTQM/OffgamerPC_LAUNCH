# PS5 CSS Selector and Rule Verifier (Writes to file)

$cssPath = "wwwroot/style.css"
if (-not (Test-Path $cssPath)) {
    Write-Error "style.css not found at $cssPath"
    exit 1
}

$css = [System.IO.File]::ReadAllText((Resolve-Path $cssPath))
# Strip comments
$css = $css -replace '/\*[\s\S]*?\*/', ''

$selectorsAndRules = @()
$currentSelector = ""
$currentRule = ""
$braceDepth = 0
$mediaQuery = ""

$selectorAccumulator = [System.Text.StringBuilder]::new()
$ruleAccumulator = [System.Text.StringBuilder]::new()

for ($i = 0; $i -lt $css.Length; $i++) {
    $c = $css[$i]
    
    if ($c -eq '{') {
        if ($braceDepth -eq 0) {
            $sel = $selectorAccumulator.ToString().Trim()
            if ($sel.StartsWith("@media")) {
                $mediaQuery = $sel
            } else {
                $currentSelector = $sel
                $mediaQuery = ""
            }
        } elseif ($braceDepth -eq 1 -and $mediaQuery -ne "") {
            $currentSelector = $selectorAccumulator.ToString().Trim()
        }
        $braceDepth++
        $selectorAccumulator.Clear()
    } elseif ($c -eq '}') {
        $braceDepth--
        if ($braceDepth -eq 0) {
            if ($mediaQuery -eq "") {
                # Normal rule
                $rule = $ruleAccumulator.ToString().Trim()
                $selectorsAndRules += [PSCustomObject]@{
                    Selector = $currentSelector
                    Rule     = $rule
                    Media    = ""
                }
            }
            $mediaQuery = ""
            $currentSelector = ""
            $ruleAccumulator.Clear()
        } elseif ($braceDepth -eq 1 -and $mediaQuery -ne "") {
            # Rule inside media query completed
            $rule = $ruleAccumulator.ToString().Trim()
            $selectorsAndRules += [PSCustomObject]@{
                Selector = $currentSelector
                Rule     = $rule
                Media    = $mediaQuery
            }
            $currentSelector = ""
            $ruleAccumulator.Clear()
        }
    } else {
        if ($braceDepth -eq 0) {
            $selectorAccumulator.Append($c) | Out-Null
        } elseif ($braceDepth -eq 1) {
            if ($mediaQuery -ne "") {
                $selectorAccumulator.Append($c) | Out-Null
            } else {
                $ruleAccumulator.Append($c) | Out-Null
            }
        } elseif ($braceDepth -eq 2 -and $mediaQuery -ne "") {
            $ruleAccumulator.Append($c) | Out-Null
        }
    }
}

$ps5Rules = $selectorsAndRules | Where-Object { $_.Selector -like '*[data-theme="ps5"]*' -or $_.Selector -like '*[data-theme=""ps5""]*' }

$outFile = "d:\Respaldos\OffgamerPC_LAUNCH\OffgamerPC_LAUNCH\.agents\challenger_ps5_layout_1\ps5_rules.txt"
$report = [System.Text.StringBuilder]::new()
$report.AppendLine("Total PS5 selectors found: $($ps5Rules.Count)")
$report.AppendLine("========================================")

foreach ($r in $ps5Rules) {
    $report.AppendLine("Selector: $($r.Selector)")
    if ($r.Media) { $report.AppendLine("Media Query: $($r.Media)") }
    $report.AppendLine("Rule:")
    $report.AppendLine($r.Rule)
    $report.AppendLine("----------------------------------------")
}

[System.IO.File]::WriteAllText($outFile, $report.ToString())
Write-Host "Wrote report to $outFile"
