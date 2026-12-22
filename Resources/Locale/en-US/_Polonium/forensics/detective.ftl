# Forensic scanner
forensic-report-notes = Notes:
forensic-report-trace-with-age = { $trace } ({ $age })
forensic-report-on-item = { $item }: { $trace }
forensic-report-latent-blood = Washed blood
forensic-report-gunshot-residue = Gunshot residue
forensic-report-reagents = Chemicals
forensic-report-reagent = { $reagent }: { $amount }u
forensic-age-just-now = just now
forensic-age-few-minutes = a few minutes ago
forensic-age-minutes = about { $minutes } minutes ago
forensic-age-old = long ago
forensic-residue-clear = clear
forensic-residue-faint = faint
forensic-silver-nitrate-examine = Silver nitrate brought out fingerprints: { $prints }
forensic-silver-nitrate-reveal = Fingerprints appear on { THE($target) }.
fibers-rag = rag
residue-wiped = wiped
spray-bottle-label-luminol = luminol
spray-bottle-label-silver-nitrate = silver nitrate

# Ballistics
ballistics-report = Ballistics
ballistics-report-gun = Barrel marks: { $signature }
ballistics-report-casing = Casing, { $round }, marks: { $signature }
ballistics-report-bullet = Bullet, { $round }, marks: { $signature }
ballistics-bullet-lodged = A bullet got stuck in your body!
ballistics-remove-bullet-verb = Remove bullet
ballistics-remove-bullet-start = { CAPITALIZE(THE($user)) } starts digging a bullet out of { THE($target) }.
ballistics-remove-bullet-done = The bullet is out of { THE($target) }.

# Serial numbers and the gun registry
gun-serial-examine = The serial number is [color=yellow]{ $serial }[/color].
gun-serial-examine-filed = [color=orange]The serial number was filed off.[/color]
gun-serial-file-verb = File off serial number
gun-serial-file-start = { CAPITALIZE(THE($user)) } starts filing something off { THE($gun) }.
gun-serial-file-done = You file the serial number off { THE($gun) }.
gun-serial-report-heading = Serial number
gun-serial-report = Number: { $serial }
gun-serial-report-filed = Number filed off
gun-serial-report-owner = Registered to: { $owner }
gun-registry-button = Gun registry
gun-registry-title = Gun registry
gun-registry-search = Number, gun or owner
gun-registry-empty = No guns found.
gun-registry-entry = { $time }  { $serial }  { $gun }, { $owner } ({ $source })
gun-registry-source-equipment = job equipment
gun-registry-source-armory = armory
gun-registry-source-cargo = cargo order
gun-registry-owner-unknown = unknown
gun-registry-owner-cargo = cargo

# Blood tracker
bloodtrak-expired = The signal is lost, the blood sample dried up.
bloodtrak-no-blood = There is no blood to sample.
bloodtrak-dried = This blood is too old.
bloodtrak-no-owner = No one matches this blood.
bloodtrak-tracking = Sample accepted, tracking.

# Autopsy
wound-log-unarmed = bare hands
wound-log-thrown = thrown: { $item }
wound-log-bullet = { $round }, marks { $signature }
wound-log-kind-gunshot = gunshot wound
wound-log-kind-blunt = blunt trauma
wound-log-kind-sharp = cut or stab wound
wound-log-kind-burn = burn
wound-log-source-unknown = unknown cause
autopsy-scanner-alive = The patient is still alive.
autopsy-scanner-start = { CAPITALIZE(THE($user)) } starts the autopsy of { THE($target) }.
autopsy-report-name = autopsy report ({ $target })
autopsy-report-unknown = unknown
autopsy-report-subject = [bold]Subject:[/bold] { $target } ({ $species })
autopsy-report-death = [bold]Time of death:[/bold] { $time }
autopsy-report-author = [bold]Examined:[/bold] { $time }, { $author }
autopsy-report-heading = [head=3]{ $heading }[/head]
autopsy-report-none = None.
autopsy-report-damage = Total damage
autopsy-report-damage-line = { $type }: { $amount }
autopsy-report-limbs = Wounds
autopsy-report-limb = [bold]{ $limb }[/bold]
autopsy-report-wound = { $time }: { $kind }, { $source }, damage { $damage }
autopsy-report-lodged = Lodged bullet: { $bullet }
autopsy-report-organs = Organs
autopsy-report-organ = { $organ }: { $health }
autopsy-report-organ-missing = { $organ }: missing
autopsy-report-organ-dead = { $organ }: dead
autopsy-report-chemicals = Chemicals in blood
autopsy-report-blood = Blood
autopsy-report-blood-group = Type: { $group }
autopsy-report-blood-volume = Volume: { $volume }u ({ $percent }%)

# Noir, glasses and bugs
noir-vision-on = The world loses its colours. Only the evidence remains.
noir-vision-off = The colours come back.
noir-vision-not-detective = It is just a hat to you. Only a detective sees the world this way.
detective-hat-candy-verb = Take candy corn
detective-hat-candy-cooldown = You just took some. Leave some for later.
detective-hat-candy-taken = You take a handful of candy corn out of the hat.
gaze-glasses-looks-into = { CAPITALIZE(THE($user)) } looks into { THE($container) }.
gaze-glasses-looks-at = { CAPITALIZE(THE($user)) } looks at { THE($target) }.
spy-bug-message = \[Bug { $frequency }\] { $speaker }: "{ $message }"
spy-bug-examine = It hides a bug on frequency [color=yellow]{ $frequency }[/color].
spy-receiver-examine = It receives frequency [color=yellow]{ $frequency }[/color].
spy-bug-frequency-verb = Set frequency
spy-bug-frequency-title = Frequency
spy-bug-frequency-prompt = Frequency ({ $min }-{ $max })
spy-bug-frequency-set = Frequency set.
spy-bug-frequency-out-of-reach = The device is out of reach.
spy-receiver-tuned = Tuned to frequency { $frequency }.
spy-receiver-no-signal = No bug with a camera on this frequency.

# Tape recorder
tape-recorder-slot-name = cassette
tape-recorder-playback = { $speaker }: "{ $text }"
tape-recorder-verb-stop = Stop
tape-recorder-verb-record = Record
tape-recorder-verb-play = Play
tape-recorder-verb-print = Print transcript
tape-recorder-verb-wipe = Wipe tape
tape-recorder-no-tape = There is no cassette.
tape-recorder-full = The tape is full.
tape-recorder-blank = The tape is blank.
tape-recorder-recording = Recording.
tape-recorder-playing = Playing.
tape-recorder-stopped = Stopped.
tape-recorder-wiped = The tape is wiped.
tape-recorder-print-cooldown = The printer is not ready yet.
tape-recorder-transcript-line = \[{ $time }\] { $speaker }: { $text }

# Crime scene
evidence-bag-full = The bag is already full.
evidence-bag-too-big = { CAPITALIZE(THE($item)) } does not fit in the bag.
evidence-bag-creature = The bag is for items, not for creatures.
evidence-bag-packed = You put { THE($item) } in the bag.
evidence-bag-empty = You empty the bag.
evidence-bag-examine = Inside: [color=yellow]{ $item }[/color].
chalk-outline-start = { CAPITALIZE(THE($user)) } starts drawing around { THE($target) }.
chalk-outline-bad-surface = You cannot draw here.
crime-barrier-limit = The projector holds up to { $max } barriers.
crime-barrier-blocked = Something is in the way.
crime-barrier-cleared = The barriers go out.
crime-zone-expired = The crime scene marking goes out.
crime-zone-off = You turn off the crime scene marking.
crime-zone-cooldown = The projector recharges, { $seconds } { $seconds ->
        [one] second
       *[other] seconds
    } left.
crime-zone-no-floor = There is no floor to mark here.
crime-zone-leave = A crime scene is being marked here. Leave the area!
crime-zone-announcement = { $user } marked a crime scene: { $location }.

# Detective's board
detective-board-title = Detective's board
detective-board-add-case = Add case
detective-board-rename-case = Rename
detective-board-remove-case = Remove case
detective-board-confirm = Are you sure?
detective-board-color-red = Red
detective-board-color-orange = Orange
detective-board-color-yellow = Yellow
detective-board-color-green = Green
detective-board-color-blue = Blue
detective-board-color-violet = Violet
detective-board-hint-no-case = Add a case first.
detective-board-hint = Use a photo or paper on the board to pin it. Drag cards to move them, click two pins to join or separate them.
detective-board-hint-string = Click the pin at the other end of the string.
detective-board-pin-tooltip = Red string
detective-board-look = Look
detective-board-edit = Edit
detective-board-unpin = Unpin
detective-board-describe = Edit evidence
detective-board-name = Name
detective-board-description = Description
detective-board-no-case = Add a case on the board first.
detective-board-pinned = You pin { THE($item) } to the board.
detective-board-full = There is no more room in this case.

# Detective's revolver
detective-revolver-modify-start = You start reinforcing the barrel.
detective-revolver-restore-start = You start undoing the changes.
detective-revolver-modified = The revolver takes .45 magnum now. It was not built for that.
detective-revolver-restored = The revolver takes .38 special again.
detective-revolver-wrong-caliber = Wrong caliber.
detective-revolver-loaded = Unload it first!
detective-revolver-misfire = { CAPITALIZE(THE($gun)) } blows up in your face!
detective-revolver-self-shot = { CAPITALIZE(THE($gun)) } goes off right in your face!
detective-revolver-examine-modified = [color=orange]The barrel and chamber look modified.[/color]
detective-revolver-skin-category = Look
detective-revolver-skin-standard = Standard
detective-revolver-skin-fitz = Fitz Special
detective-revolver-skin-police = Police Positive
detective-revolver-skin-blued = Blued steel
detective-revolver-skin-stainless = Stainless steel
detective-revolver-skin-gold = Gold trim
detective-revolver-skin-leopard = Leopard spots
detective-revolver-skin-peacemaker = Peacemaker
detective-revolver-skin-panther = Black panther

# Reagents
reagent-name-luminol = luminol
reagent-desc-luminol = Makes washed blood glow. Mild poison.
reagent-name-silver-nitrate = silver nitrate
reagent-desc-silver-nitrate = Brings out fingerprints on items. Mild poison.
reagent-name-fingerprint-nanites = fingerprint nanites
reagent-desc-fingerprint-nanites = Nanites that rewrite the lines of the fingers of whoever drinks them.
fingerprint-nanites-effect = Your fingertips itch and burn.
entity-effect-guidebook-rewrite-fingerprints =
    { $chance ->
        [1] Changes
       *[other] change
    } fingerprints

# Uplink
uplink-spy-cig-pack-name = Bugged Cigarette Pack
uplink-spy-cig-pack-desc = A cigarette pack with a hidden microphone, together with a receiver. Leave it on a table and listen.
