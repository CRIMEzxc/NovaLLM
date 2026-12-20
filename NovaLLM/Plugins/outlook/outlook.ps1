# NovaLLM plugin: sends an e-mail (or saves a draft) with Outlook on this PC.
# NovaLLM puts the values from the model in the NOVA_ARGS environment variable, as JSON.
# Needs the classic Outlook desktop app (the "new Outlook" can't be controlled by other programs).
param([string]$Mode = 'draft')
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$a = $env:NOVA_ARGS | ConvertFrom-Json
if ([string]::IsNullOrWhiteSpace($a.to)) { throw 'The recipient is missing.' }
if ([string]::IsNullOrWhiteSpace($a.subject)) { throw 'The subject is missing.' }
$to = ($a.to -split '[;,]' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
$cc = if ($a.cc) { ($a.cc -split '[;,]' | ForEach-Object { $_.Trim() } | Where-Object { $_ }) } else { @() }
foreach ($address in @($to) + @($cc)) {
    if ($address -notmatch '^[^@\s]+@[^@\s]+\.[^@\s]+$') { throw "This doesn't look like an e-mail address: $address" }
}

try { $outlook = New-Object -ComObject Outlook.Application }
catch { throw 'Outlook (the classic desktop app) is not installed on this PC, or it could not be opened.' }

$mail = $outlook.CreateItem(0)   # 0 = an e-mail
$mail.To = ($to -join '; ')
if ($cc.Count -gt 0) { $mail.CC = ($cc -join '; ') }
$mail.Subject = [string]$a.subject
$mail.Body = [string]$a.body

if ($Mode -eq 'send') {
    $mail.Send()
    "Sent with Outlook to $($to -join ', '): $($a.subject)"
} else {
    $mail.Save()
    "Saved to the Drafts folder in Outlook (not sent yet), to $($to -join ', '): $($a.subject)"
}
