"""NovaLLM plugin: Gmail. Reads with IMAP and sends with SMTP, using a Google app password.
NovaLLM gives the values from the model on standard input (JSON), and your settings as environment variables."""
import email, email.policy, imaplib, json, os, re, smtplib, sys, time
from email.header import decode_header, make_header
from email.message import EmailMessage
from email.utils import getaddresses, parsedate_to_datetime

def fail(text):
    print(text)
    sys.exit(1)

args = json.load(sys.stdin)
mode = sys.argv[1] if len(sys.argv) > 1 else ""
user = os.environ.get("GMAIL_ADDRESS", "").strip()
password = os.environ.get("GMAIL_APP_PASSWORD", "").replace(" ", "").strip()
if not user or not password:
    fail("Gmail is not set up yet: in NovaLLM, open Settings > Tools and plugins > Gmail, and fill in your address and an app password.")

def text(value):
    try:
        return str(make_header(decode_header(value or "")))
    except Exception:
        return value or ""

def addresses(value):
    out = [a for _, a in getaddresses([value or ""]) if a]
    for a in out:
        if not re.fullmatch(r"[^@\s]+@[^@\s]+\.[^@\s]+", a):
            fail(f"This doesn't look like an e-mail address: {a}")
    return out

def imap():
    try:
        m = imaplib.IMAP4_SSL("imap.gmail.com", 993)
        m.login(user, password)
        return m
    except imaplib.IMAP4.error:
        fail("Gmail refused the login. Check the address and the app password (a normal Google password doesn't work here).")
    except OSError as e:
        fail(f"Can't reach Gmail: {e}")

def folder(m, flag):
    """The folder with this special use (\\All, \\Drafts). Its name depends on the Gmail language, so we look it up."""
    _, rows = m.list()
    for row in rows or []:
        line = row.decode("utf-8", "replace")
        if flag in line:
            name = line.rsplit(' "/" ', 1)[-1].strip()
            return name
    return "INBOX"

def body_of(msg):
    plain, html = None, None
    for part in msg.walk():
        if part.get_content_maintype() == "multipart" or part.get_filename():
            continue
        try:
            payload = part.get_content()
        except Exception:
            continue
        if part.get_content_type() == "text/plain" and plain is None:
            plain = payload
        elif part.get_content_type() == "text/html" and html is None:
            html = payload
    if plain:
        return plain
    if html:
        html = re.sub(r"(?is)<(script|style).*?</\1>", " ", html)
        html = re.sub(r"(?i)<br\s*/?>|</p>|</div>", "\n", html)
        return re.sub(r"[ \t]+", " ", re.sub(r"<[^>]+>", " ", html))
    return ""

if mode == "search":
    query = (args.get("query") or "in:inbox").strip()
    count = max(1, min(int(args.get("max") or 10), 25))
    m = imap()
    m.select(folder(m, "\\All"), readonly=True)
    m.literal = query.encode("utf-8")
    status, data = m.uid("SEARCH", "CHARSET", "UTF-8", "X-GM-RAW")
    if status != "OK":
        fail("Gmail didn't understand this search.")
    uids = (data[0] or b"").split()[-count:][::-1]
    if not uids:
        print("No e-mails found.")
        sys.exit(0)
    status, data = m.uid("FETCH", b",".join(uids).decode(), "(X-GM-MSGID FLAGS BODY.PEEK[HEADER.FIELDS (FROM SUBJECT DATE)])")
    rows = []
    for item in data:
        if not isinstance(item, tuple):
            continue
        meta = item[0].decode("utf-8", "replace")
        gid = re.search(r"X-GM-MSGID (\d+)", meta)
        head = email.message_from_bytes(item[1])
        unread = "\\Seen" not in meta
        try:
            when = parsedate_to_datetime(head["Date"]).strftime("%Y-%m-%d %H:%M")
        except Exception:
            when = head["Date"] or ""
        rows.append(f"[{gid.group(1) if gid else '?'}] {when} | {text(head['From'])} | {text(head['Subject'])}{' (unread)' if unread else ''}")
    m.logout()
    print(f"{len(rows)} e-mails (newest first). To open one, use gmail_read with the number in [ ].")
    print("\n".join(rows))

elif mode == "read":
    gid = re.sub(r"\D", "", str(args.get("id", "")))
    if not gid:
        fail("Give the number of the e-mail, from gmail_search.")
    m = imap()
    m.select(folder(m, "\\All"), readonly=True)
    status, data = m.uid("SEARCH", "X-GM-MSGID", gid)
    uids = (data[0] or b"").split() if status == "OK" else []
    if not uids:
        fail("This e-mail was not found.")
    status, data = m.uid("FETCH", uids[0].decode(), "(BODY.PEEK[])")
    raw = next(i[1] for i in data if isinstance(i, tuple))
    msg = email.message_from_bytes(raw, policy=email.policy.default)
    files = [p.get_filename() for p in msg.walk() if p.get_filename()]
    body = re.sub(r"\n{3,}", "\n\n", body_of(msg)).strip()
    print(f"From: {msg['From']}\nTo: {msg['To']}\nDate: {msg['Date']}\nSubject: {msg['Subject']}")
    if files:
        print("Attachments: " + ", ".join(files))
    print("\n" + (body[:8000] + "\n[... cut]" if len(body) > 8000 else body))
    m.logout()

elif mode in ("send", "draft"):
    to = addresses(args.get("to"))
    cc = addresses(args.get("cc"))
    if not to:
        fail("The recipient is missing.")
    msg = EmailMessage()
    msg["From"] = user
    msg["To"] = ", ".join(to)
    if cc:
        msg["Cc"] = ", ".join(cc)
    msg["Subject"] = args.get("subject") or ""
    msg.set_content(args.get("body") or "")
    if mode == "send":
        try:
            with smtplib.SMTP_SSL("smtp.gmail.com", 465, timeout=30) as s:
                s.login(user, password)
                s.send_message(msg)
        except smtplib.SMTPAuthenticationError:
            fail("Gmail refused the login. Check the address and the app password.")
        except (smtplib.SMTPException, OSError) as e:
            fail(f"Sending failed: {e}")
        print(f"Sent from {user} to {', '.join(to)}: {msg['Subject']}")
    else:
        m = imap()
        m.append(folder(m, "\\Drafts"), "(\\Draft)", imaplib.Time2Internaldate(time.time()), msg.as_bytes())
        m.logout()
        print(f"Saved as a draft in Gmail (not sent), to {', '.join(to)}: {msg['Subject']}")
else:
    fail("Unknown mode.")
