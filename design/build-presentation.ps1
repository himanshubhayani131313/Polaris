$ErrorActionPreference = 'Stop'
$path = 'D:\HCL Hackathon\CAR-Corrective-Action-Request.pptx'
$preview = 'D:\HCL Hackathon\design\ppt-preview'

function Rgb([int]$r, [int]$g, [int]$b) { $r + ($g * 256) + ($b * 65536) }
$navy = Rgb 16 32 51
$ink = Rgb 20 32 51
$gold = Rgb 196 146 62
$white = Rgb 255 255 255
$muted = Rgb 90 104 120
$soft = Rgb 244 246 249
$card = Rgb 255 255 255
$line = Rgb 220 226 232
$green = Rgb 27 107 74

$started = $false
try {
  $ppt = [Runtime.InteropServices.Marshal]::GetActiveObject('PowerPoint.Application')
} catch {
  $ppt = New-Object -ComObject PowerPoint.Application
  $started = $true
}
$ppt.Visible = -1
$ppt.DisplayAlerts = 1

$pres = $ppt.Presentations.Add()
$pres.PageSetup.SlideWidth = 960
$pres.PageSetup.SlideHeight = 540

function Add-Shape($slide, [int]$type, [double]$l, [double]$t, [double]$w, [double]$h, $fill, [switch]$NoLine) {
  $s = $slide.Shapes.AddShape($type, $l, $t, $w, $h)
  $s.Fill.ForeColor.RGB = $fill
  if ($NoLine) { $s.Line.Visible = 0 } else { $s.Line.ForeColor.RGB = $fill }
  return $s
}

function Add-Text($slide, [double]$l, [double]$t, [double]$w, [double]$h, [string]$text, [int]$size, [bool]$bold, $color, [int]$align, [int]$anchor) {
  $s = $slide.Shapes.AddTextbox(1, $l, $t, $w, $h)
  $s.Line.Visible = 0
  $s.Fill.Visible = 0
  $tf = $s.TextFrame
  $tf.WordWrap = -1
  $tf.AutoSize = 0
  $tf.MarginLeft = 0
  $tf.MarginRight = 0
  $tf.MarginTop = 0
  $tf.MarginBottom = 0
  $tf.VerticalAnchor = $anchor
  $tr = $tf.TextRange
  $tr.Text = $text
  $tr.Font.Name = 'Calibri'
  $tr.Font.Size = $size
  $tr.Font.Bold = $(if ($bold) { -1 } else { 0 })
  $tr.Font.Color.RGB = $color
  $tr.ParagraphFormat.Alignment = $align
  $tr.ParagraphFormat.SpaceAfter = 0
  $tr.ParagraphFormat.SpaceBefore = 0
  return $s
}

function Add-ContentSlide($pres, [string]$kicker, [string]$title) {
  $slide = $pres.Slides.Add($pres.Slides.Count + 1, 12)
  $slide.FollowMasterBackground = 0
  $slide.Background.Fill.ForeColor.RGB = $soft
  Add-Shape $slide 1 0 0 8 540 $navy -NoLine | Out-Null
  Add-Text $slide 36 22 700 16 $kicker 12 $true $gold 1 1 | Out-Null
  Add-Text $slide 36 40 820 36 $title 28 $true $navy 1 1 | Out-Null
  Add-Shape $slide 1 36 84 56 3 $gold -NoLine | Out-Null
  $n = $pres.Slides.Count
  Add-Text $slide 36 512 640 18 'CAR  |  Corrective Action Request  |  Acme Rockets demo' 11 $false $muted 1 1 | Out-Null
  Add-Text $slide 860 512 64 18 ([string]$n) 11 $false $muted 3 1 | Out-Null
  return $slide
}

# 1. Title
$s = $pres.Slides.Add(1, 12)
$s.FollowMasterBackground = 0
$s.Background.Fill.ForeColor.RGB = $navy
Add-Shape $s 1 0 0 960 6 $gold -NoLine | Out-Null
Add-Text $s 56 128 800 20 'HCLTECH  |  POLARIS  |  HACKATHON' 13 $true $gold 1 1 | Out-Null
Add-Text $s 56 162 820 28 'CAR' 20 $true $gold 1 1 | Out-Null
Add-Text $s 56 192 840 70 'Corrective Action Request' 40 $true $white 1 1 | Out-Null
Add-Text $s 56 278 720 70 'A quality engineer raises a nonconformance. The assigned owner contains it and removes the cause. An approver verifies the fix before it can close.' 18 $false $white 1 1 | Out-Null
Add-Shape $s 1 0 456 960 84 (Rgb 10 22 36) -NoLine | Out-Null
Add-Text $s 56 474 250 28 'Angular 20' 16 $true $white 1 1 | Out-Null
Add-Text $s 56 496 250 20 '.NET 10 API' 13 $false (Rgb 190 198 208) 1 1 | Out-Null
Add-Text $s 340 474 250 28 'SQL Server' 16 $true $white 1 1 | Out-Null
Add-Text $s 340 496 250 20 'CarDb  |  local sign-in' 13 $false (Rgb 190 198 208) 1 1 | Out-Null
Add-Text $s 640 474 260 28 'Synthetic data' 16 $true $white 1 1 | Out-Null
Add-Text $s 640 496 260 20 'Acme Rockets plants' 13 $false (Rgb 190 198 208) 1 1 | Out-Null

# 2. Product
$s = Add-ContentSlide $pres 'THE PRODUCT' 'What this system does'
$points = @(
  @('The server owns the workflow', 'The screen shows the next allowed step. It does not keep a second copy of the rules.'),
  @('Every change is audited', 'History is written in the same transaction as the CAR. A SQL trigger blocks edits and deletes.'),
  @('Each person sees their own work', 'An initiator sees CARs they created. An owner sees CARs assigned to them. An approver sees CARs they approve, plus CARs they own.'),
  @('A hidden CAR is not found', 'If the signed-in person cannot view it, the API returns 404. A user with no CAR role gets 403.')
)
$y = 112
foreach ($p in $points) {
  Add-Shape $s 5 36 $y 888 86 $card | Out-Null
  $bar = Add-Shape $s 1 36 $y 6 86 $gold -NoLine
  Add-Text $s 60 ($y + 14) 820 24 $p[0] 18 $true $navy 1 1 | Out-Null
  Add-Text $s 60 ($y + 42) 840 32 $p[1] 15 $false $muted 1 1 | Out-Null
  $y += 96
}

# 3. Roles
$s = Add-ContentSlide $pres 'PEOPLE' 'Three roles, three views'
$roles = @(
  @('Initiator', 'Quality engineer', 'Creates the draft, opens it, and comments. The list, dashboard, and detail show only CARs this person created.'),
  @('Owner', 'Assigned fixer', 'Records containment, root cause, and the corrective plan. The list shows only CARs assigned to this person.'),
  @('Approver', 'Quality manager', 'Closes, sends back, cancels, and reassigns. Sees CARs they approve, and any CAR assigned to them as owner.')
)
$x = 36
foreach ($r in $roles) {
  Add-Shape $s 5 $x 118 288 280 $card | Out-Null
  Add-Shape $s 1 $x 118 288 8 $navy -NoLine | Out-Null
  Add-Text $s ($x + 22) 148 244 32 $r[0] 26 $true $navy 1 1 | Out-Null
  Add-Text $s ($x + 22) 186 244 22 $r[1] 14 $true $gold 1 1 | Out-Null
  Add-Text $s ($x + 22) 226 244 140 $r[2] 15 $false $ink 1 1 | Out-Null
  $x += 304
}
Add-Text $s 36 420 888 70 'A person can hold more than one role. The union of those rules is what they see. Users cannot grant roles to themselves. The owner picker lists owners. The approver picker lists approvers.' 15 $false $muted 1 1 | Out-Null

# 4. Workflow
$s = Add-ContentSlide $pres 'WORKFLOW' 'One path from draft to closed'
$steps = @('Draft','Open','Contain','Cause','Fix','Verify','Closed')
$labels = @('Draft','Open','Containment','Root cause','Action','Verify','Closed')
$x = 36
for ($i = 0; $i -lt $steps.Count; $i++) {
  $fill = $(if ($i -eq 6) { $green } else { $navy })
  Add-Shape $s 5 $x 140 112 64 $fill -NoLine | Out-Null
  Add-Text $s $x 140 112 64 $labels[$i] 13 $true $white 2 3 | Out-Null
  if ($i -lt 6) {
    Add-Text $s ($x + 112) 140 16 64 '>' 16 $true $gold 2 3 | Out-Null
  }
  $x += 128
}
Add-Shape $s 5 36 240 888 78 $card | Out-Null
Add-Text $s 56 254 848 22 'Send back' 16 $true $navy 1 1 | Out-Null
Add-Text $s 56 278 848 28 'From Verification the approver can return the CAR to Corrective action. The screen label is Send back to owner. A reason is required.' 14 $false $muted 1 1 | Out-Null
Add-Shape $s 5 36 332 430 110 $card | Out-Null
Add-Text $s 56 348 390 22 'Cancel' 16 $true $navy 1 1 | Out-Null
Add-Text $s 56 376 390 52 'An approver can cancel from any stage that is not Closed or Cancelled. A comment is required.' 14 $false $muted 1 1 | Out-Null
Add-Shape $s 5 482 332 442 110 $card | Out-Null
Add-Text $s 502 348 400 22 'Final' 16 $true $navy 1 1 | Out-Null
Add-Text $s 502 376 400 52 'Closed and Cancelled stop. No further transition, comment, or upload. The record and the history stay readable.' 14 $false $muted 1 1 | Out-Null

# 5. Stage rules
$s = Add-ContentSlide $pres 'RULES' 'Who may move the CAR, and what is required'
$rows = @(
  @('Move', 'Who', 'Required before the move'),
  @('Draft to Open', 'Initiator who created it', 'Title, description, source, severity, plant, owner, approver, due date'),
  @('Open to Containment', 'Assigned owner', 'The CAR is open'),
  @('Containment to Root cause', 'Assigned owner', 'Containment action'),
  @('Root cause to Corrective action', 'Assigned owner', 'Root cause'),
  @('Corrective action to Verification', 'Assigned owner', 'Corrective action plan'),
  @('Verification to Closed', 'Approver', 'Verification notes'),
  @('Verification to Corrective action', 'Approver', 'A comment. This is send back.')
)
$y = 108
foreach ($row in $rows) {
  $head = ($y -eq 108)
  $bg = $(if ($head) { $navy } else { $card })
  $fg = $(if ($head) { $white } else { $ink })
  $sub = $(if ($head) { $white } else { $muted })
  Add-Shape $s 1 36 $y 888 42 $bg | Out-Null
  Add-Text $s 48 ($y + 8) 280 26 $row[0] 13 $true $fg 1 3 | Out-Null
  Add-Text $s 330 ($y + 8) 200 26 $row[1] 13 $(if ($head) { $true } else { $false }) $fg 1 3 | Out-Null
  Add-Text $s 540 ($y + 8) 370 26 $row[2] 13 $(if ($head) { $true } else { $false }) $(if ($head) { $white } else { $ink }) 1 3 | Out-Null
  $y += 44
}

# 6. Architecture
$s = Add-ContentSlide $pres 'ARCHITECTURE' 'Clean architecture, one direction'
$layers = @(
  @('Angular 20', 'Screens and the API client. Sends the bearer token.'),
  @('Car.Api', 'HTTP, JWT, OpenAPI, health, and the outbox.'),
  @('Application', 'Use cases, DTOs, and the notification payload.'),
  @('Infrastructure', 'EF Core, SQL Server, files, and email.'),
  @('Domain', 'Workflow and file rules. No ASP.NET. No EF.')
)
$x = 36
foreach ($layer in $layers) {
  Add-Shape $s 5 $x 120 168 160 $navy -NoLine | Out-Null
  Add-Text $s ($x + 12) 134 144 48 $layer[0] 15 $true $white 1 1 | Out-Null
  Add-Text $s ($x + 12) 186 144 80 $layer[1] 12 $false (Rgb 210 216 222) 1 1 | Out-Null
  $x += 180
}
$facts = @(
  @('Same transaction', 'The CAR, its history row, and the notification outbox commit together.'),
  @('Failed email stays queued', 'A send failure records the error and retries. It does not roll back the CAR.'),
  @('Numbers from SQL', 'CAR-YYYY-NNNN comes from a sequence that starts at 21, after the seed file.')
)
$x = 36
foreach ($f in $facts) {
  Add-Shape $s 5 $x 300 288 150 $card | Out-Null
  Add-Text $s ($x + 18) 318 252 28 $f[0] 16 $true $navy 1 1 | Out-Null
  Add-Text $s ($x + 18) 354 252 76 $f[1] 14 $false $muted 1 1 | Out-Null
  $x += 304
}

# 7. Security
$s = Add-ContentSlide $pres 'SECURITY' 'Fail closed'
$sec = @(
  @('JWT bearer', 'HS256, issuer car-api, audience car-web, 8 hours. The caller is the token, never a user id in the body.'),
  @('Passwords', 'ASP.NET Core PasswordHasher. The plain password is never stored.'),
  @('Lockout', 'Five failed attempts lock that email for five minutes and return 429.'),
  @('CSRF header', 'State-changing calls other than login must send X-Requested-With. The token is not a cookie.'),
  @('Concurrency', 'Updates send the row version. A stale save is 409: This CAR changed. Reload.'),
  @('Audit', 'CarHistory is append-only. The trigger TR_CarHistory_BlockChange blocks UPDATE and DELETE.')
)
$coords = @(
  @(36, 112), @(492, 112),
  @(36, 244), @(492, 244),
  @(36, 376), @(492, 376)
)
for ($i = 0; $i -lt $sec.Count; $i++) {
  $x = $coords[$i][0]
  $y = $coords[$i][1]
  Add-Shape $s 5 $x $y 432 118 $card | Out-Null
  Add-Text $s ($x + 18) ($y + 14) 396 24 $sec[$i][0] 16 $true $navy 1 1 | Out-Null
  Add-Text $s ($x + 18) ($y + 44) 396 60 $sec[$i][1] 13 $false $muted 1 1 | Out-Null
}

# 8. Files and mail
$s = Add-ContentSlide $pres 'FILES AND MAIL' 'Untrusted files, short notifications'
Add-Shape $s 5 36 112 432 370 $card | Out-Null
Add-Text $s 56 128 392 24 'Attachments' 20 $true $navy 1 1 | Out-Null
$att = @(
  '25 MB, and at most 20 files on one CAR.',
  'JPG, PNG, HEIC, PDF, DOCX, XLSX, PPTX, TXT, CSV.',
  'Extension and magic bytes. An exe renamed to pdf is rejected.',
  'Bytes live outside the web root. The stored name is an id.',
  'Download is attachment disposition, with nosniff.',
  'Remove is a soft delete. Closed and Cancelled are read-only.'
)
$y = 168
foreach ($line in $att) {
  Add-Text $s 56 $y 392 28 $line 14 $false $ink 1 1 | Out-Null
  $y += 46
}
Add-Shape $s 5 488 112 436 370 $card | Out-Null
Add-Text $s 508 128 396 24 'Notifications' 20 $true $navy 1 1 | Out-Null
$mail = @(
  'Opened, reassigned, sent to verification, rejected, closed, cancelled, due soon, and overdue.',
  'The HTML body has the number, title, severity, status, due date, and a link. It does not include the long description.',
  'Every recipient is redirected to car-demo@acme.test. The dedup key still uses the original address.',
  'Azure Communication Services when configured. Otherwise the message is logged and not delivered. Teams is logged. Slack is not used.'
)
$y = 172
foreach ($line in $mail) {
  Add-Text $s 508 $y 396 70 $line 14 $false $ink 1 1 | Out-Null
  $y += 74
}

# 9. Screens and demo
$s = Add-ContentSlide $pres 'DEMO' 'Walk it as three people'
$demo = @(
  @('1', 'Himanshu', 'Initiator', 'Sign in from the login card. Create a draft, assign Ram as owner and Jana as approver, then open it.'),
  @('2', 'Ram', 'Owner', 'Sign in. Record containment, the root cause, and the corrective plan. Send the CAR to verification.'),
  @('3', 'Jana', 'Approver', 'Close it with verification notes, or send it back to the owner. Cancel needs a comment.')
)
$y = 112
foreach ($d in $demo) {
  Add-Shape $s 5 36 $y 888 92 $card | Out-Null
  Add-Shape $s 5 52 ($y + 22) 48 48 $navy -NoLine | Out-Null
  Add-Text $s 52 ($y + 22) 48 48 $d[0] 20 $true $white 2 3 | Out-Null
  Add-Text $s 118 ($y + 16) 220 24 $d[1] 18 $true $navy 1 1 | Out-Null
  Add-Text $s 118 ($y + 42) 220 22 $d[2] 13 $true $gold 1 1 | Out-Null
  Add-Text $s 340 ($y + 22) 560 52 $d[3] 15 $false $ink 1 1 | Out-Null
  $y += 104
}
Add-Text $s 36 430 888 60 'Then open history. Sign in as Ram again and confirm another owner''s CARs are not in the list. The login page shows the email and the shared password, so the walkthrough does not depend on memory.' 14 $false $muted 1 1 | Out-Null

# 10. Run
$s = Add-ContentSlide $pres 'RUN IT' 'A new machine starts without extra secrets'
Add-Shape $s 5 36 112 430 250 $card | Out-Null
Add-Text $s 56 128 390 24 'Start' 18 $true $navy 1 1 | Out-Null
Add-Text $s 56 164 390 180 "1. SQL Server is installed.`r2. dotnet run --project src/Car.Api --launch-profile http`r3. In web: npm install, then npm start.`r`rDevelopment applies pending migrations, then inserts any demo user that is missing. It does not delete users or roles." 14 $false $ink 1 1 | Out-Null
Add-Shape $s 5 486 112 438 250 $card | Out-Null
Add-Text $s 506 128 398 24 'Sign in' 18 $true $navy 1 1 | Out-Null
Add-Text $s 506 164 398 180 "Password  CarDemo-2026!`r`rhimanshu@acme.test    Initiator`rram@acme.test             Owner`rjana@acme.test             Approver`r`rThe same password is printed on the login page." 14 $false $ink 1 1 | Out-Null
Add-Shape $s 5 36 378 888 110 $navy -NoLine | Out-Null
Add-Text $s 56 396 848 24 'Where to open it' 14 $true $gold 1 1 | Out-Null
Add-Text $s 56 424 848 44 'UI  http://localhost:4200     API  http://localhost:5252     Swagger  /swagger     Health  /health     Ready  /health/ready' 15 $false $white 1 1 | Out-Null

# 11. Built and left out
$s = Add-ContentSlide $pres 'SCOPE' 'What is in this build'
Add-Shape $s 5 36 112 432 370 $card | Out-Null
Add-Text $s 56 128 392 24 'In the build' 18 $true $navy 1 1 | Out-Null
$inn = @(
  'Draft through close, send back, and cancel.',
  'Role visibility on list, detail, files, and notifications.',
  'JWT sign-in, lockout, and Problem Details.',
  'Attachments with type and size checks.',
  'Notification outbox, redirect, and dedup.',
  'Seed of synthetic Acme Rockets CARs.',
  'Domain, API, and Angular tests. Swagger UI.'
)
$y = 168
foreach ($line in $inn) {
  Add-Text $s 56 $y 392 26 $line 14 $false $ink 1 1 | Out-Null
  $y += 40
}
Add-Shape $s 5 488 112 436 370 $card | Out-Null
Add-Text $s 508 128 396 24 'Left for later' 18 $true $navy 1 1 | Out-Null
$out = @(
  'Hosted deploy, CI, and Application Insights.',
  'Entra ID, Google, or Microsoft sign-in.',
  'CSV or audit-pack export.',
  'A live mailbox and a live Teams post, until those credentials are supplied. The outbox still records the message.',
  'Full 8D, supplier portal, and ERP integration.'
)
$y = 168
foreach ($line in $out) {
  Add-Text $s 508 $y 396 52 $line 14 $false $ink 1 1 | Out-Null
  $y += 58
}

# 12. Close
$s = $pres.Slides.Add($pres.Slides.Count + 1, 12)
$s.FollowMasterBackground = 0
$s.Background.Fill.ForeColor.RGB = $navy
Add-Shape $s 1 0 0 960 6 $gold -NoLine | Out-Null
Add-Text $s 56 150 800 20 'REVIEW' 13 $true $gold 1 1 | Out-Null
Add-Text $s 56 184 820 140 "The server decides.`rThe history does not change.`rEach person sees their own CARs." 28 $true $white 1 1 | Out-Null
Add-Text $s 56 360 800 28 'Questions' 20 $true $gold 1 1 | Out-Null
Add-Text $s 56 396 800 40 'Swagger is at http://localhost:5252/swagger. The login page carries the demo emails and the shared password.' 16 $false (Rgb 210 216 222) 1 1 | Out-Null

if (Test-Path $path) { Remove-Item $path -Force }
$pres.SaveAs($path)
if (Test-Path $preview) { Remove-Item $preview -Recurse -Force }
New-Item -ItemType Directory -Path $preview | Out-Null
$pres.SaveAs($preview, 18)
$pres.Close()
if ($started -and $ppt.Presentations.Count -eq 0) { $ppt.Quit() }
Write-Output "SAVED $path"
Write-Output ("SLIDES " + (Get-ChildItem $preview -Filter *.png | Measure-Object).Count)
