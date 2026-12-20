-- NovaLLM plugin: sends an e-mail (or saves a draft) with Outlook on this Mac.
-- NovaLLM puts the values from the model in the NOVA_ARGS environment variable, as JSON.
-- Needs Outlook for Mac with "Legacy Outlook" (the new Outlook can't be controlled by scripts).
-- The first time, macOS asks whether NovaLLM may control Outlook: allow it.

on arg(k)
	try
		set v to do shell script "/usr/bin/printenv NOVA_ARGS | /usr/bin/plutil -extract " & quoted form of k & " raw -o - -" without altering line endings
		if v ends with (ASCII character 10) then set v to text 1 thru -2 of v
		return v
	on error
		return ""
	end try
end arg

on addresses(s)
	set AppleScript's text item delimiters to {",", ";"}
	set parts to text items of s
	set AppleScript's text item delimiters to ""
	set out to {}
	repeat with p in parts
		set t to do shell script "printf %s " & quoted form of (p as text) & " | /usr/bin/xargs"
		if t is not "" then set end of out to t
	end repeat
	return out
end addresses

on run argv
	set mode to "draft"
	if (count of argv) > 0 then set mode to item 1 of argv
	set toList to addresses(arg("to"))
	set ccList to addresses(arg("cc"))
	set subj to arg("subject")
	set body to arg("body")
	if toList is {} then error "The recipient is missing."
	if subj is "" then error "The subject is missing."
	tell application "Microsoft Outlook"
		set m to make new outgoing message with properties {subject:subj, plain text content:body}
		repeat with a in toList
			make new to recipient at m with properties {email address:{address:(a as text)}}
		end repeat
		repeat with a in ccList
			make new cc recipient at m with properties {email address:{address:(a as text)}}
		end repeat
		if mode is "send" then
			send m
		end if
	end tell
	set AppleScript's text item delimiters to ", "
	set who to toList as text
	set AppleScript's text item delimiters to ""
	if mode is "send" then return "Sent with Outlook to " & who & ": " & subj
	return "Saved as a draft in Outlook (not sent yet), to " & who & ": " & subj
end run
