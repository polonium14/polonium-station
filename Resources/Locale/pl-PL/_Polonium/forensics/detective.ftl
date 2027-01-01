# Forensic scanner
forensic-report-notes = Notatki:
forensic-report-trace-with-age = { $trace } ({ $age })
forensic-report-on-item = { $item }: { $trace }
forensic-report-latent-blood = Zmyta krew
forensic-report-gunshot-residue = Osad prochowy
forensic-report-reagents = Substancje chemiczne
forensic-report-reagent = { $reagent }: { $amount } j.
forensic-age-just-now = przed chwilą
forensic-age-few-minutes = kilka minut temu
forensic-age-minutes = około { $minutes } minut temu
forensic-age-old = dawno temu
forensic-residue-clear = wyraźny
forensic-residue-faint = słaby
forensic-silver-nitrate-examine = Azotan srebra uwidocznił odciski palców: { $prints }
forensic-silver-nitrate-reveal = { CAPITALIZE($target) }: widać odciski palców.
fibers-rag = szmaciane
residue-wiped = wytarty
spray-bottle-label-luminol = luminol
spray-bottle-label-silver-nitrate = azotan srebra

# Ballistics
ballistics-report = Balistyka
ballistics-report-gun = Ślady lufy: { $signature }
ballistics-report-casing = Łuska, { $round }, ślady: { $signature }
ballistics-report-bullet = Pocisk, { $round }, ślady: { $signature }
ballistics-bullet-lodged = Pocisk utknął w twoim ciele!
ballistics-remove-bullet-verb = Wyjmij pocisk
ballistics-remove-bullet-start = { CAPITALIZE($user) } zaczyna wydłubywać pocisk. Ranny: { $target }.
ballistics-remove-bullet-done = Pocisk wyjęty. Ranny: { $target }.

# Serial numbers and the gun registry
gun-serial-examine = Numer seryjny: [color=yellow]{ $serial }[/color].
gun-serial-examine-filed = [color=orange]Numer seryjny został spiłowany.[/color]
gun-serial-file-verb = Spiłuj numer seryjny
gun-serial-file-start = { CAPITALIZE($user) } zaczyna coś piłować: { $gun }.
gun-serial-file-done = Numer seryjny spiłowany: { $gun }.
gun-serial-report-heading = Numer seryjny
gun-serial-report = Numer: { $serial }
gun-serial-report-filed = Numer spiłowany
gun-serial-report-owner = Zarejestrowany właściciel: { $owner }
gun-registry-button = Rejestr broni
gun-registry-title = Rejestr broni
gun-registry-search = Numer, broń lub właściciel
gun-registry-empty = Nie znaleziono broni.
gun-registry-entry = { $time }  { $serial }  { $gun }, { $owner } ({ $source })
gun-registry-source-equipment = wyposażenie stanowiska
gun-registry-source-armory = zbrojownia
gun-registry-source-cargo = zamówienie z dostaw
gun-registry-owner-unknown = nieznany
gun-registry-owner-cargo = dostawy

# Blood tracker
bloodtrak-expired = Sygnał utracony, próbka krwi wyschła.
bloodtrak-no-blood = Nie ma tu krwi do pobrania.
bloodtrak-dried = Ta krew jest za stara.
bloodtrak-no-owner = Ta krew do nikogo nie pasuje.
bloodtrak-tracking = Próbka przyjęta, trwa namierzanie.

# Autopsy
wound-log-unarmed = gołe ręce
wound-log-thrown = rzut: { $item }
wound-log-bullet = { $round }, ślady { $signature }
wound-log-kind-gunshot = rana postrzałowa
wound-log-kind-blunt = uraz od uderzenia
wound-log-kind-sharp = rana cięta lub kłuta
wound-log-kind-burn = oparzenie
wound-log-source-unknown = nieznana przyczyna
autopsy-scanner-alive = Pacjent wciąż żyje.
autopsy-scanner-start = { CAPITALIZE($user) } zaczyna sekcję zwłok: { $target }.
autopsy-report-name = raport z sekcji zwłok ({ $target })
autopsy-report-unknown = nieznany
autopsy-report-subject = [bold]Zwłoki:[/bold] { $target } ({ $species })
autopsy-report-death = [bold]Czas zgonu:[/bold] { $time }
autopsy-report-author = [bold]Badanie:[/bold] { $time }, { $author }
autopsy-report-heading = [head=3]{ $heading }[/head]
autopsy-report-none = Brak.
autopsy-report-damage = Łączne obrażenia
autopsy-report-damage-line = { $type }: { $amount }
autopsy-report-limbs = Rany
autopsy-report-limb = [bold]{ $limb }[/bold]
autopsy-report-wound = { $time }: { $kind }, { $source }, obrażenia { $damage }
autopsy-report-lodged = Pocisk w ciele: { $bullet }
autopsy-report-organs = Organy
autopsy-report-organ = { $organ }: { $health }
autopsy-report-organ-missing = { $organ }: brak
autopsy-report-organ-dead = { $organ }: martwy organ
autopsy-report-chemicals = Substancje we krwi
autopsy-report-blood = Krew
autopsy-report-blood-group = Grupa: { $group }
autopsy-report-blood-volume = Objętość: { $volume } j. ({ $percent }%)

# Noir, glasses and bugs
noir-vision-on = Świat traci kolory. Zostają tylko dowody.
noir-vision-off = Kolory wracają.
noir-vision-not-detective = Dla ciebie to zwykły kapelusz. Tylko detektyw widzi świat w ten sposób.
detective-hat-candy-verb = Weź cukierkową kukurydzę
detective-hat-candy-cooldown = Dopiero co był cukierek. Zostaw coś na później.
detective-hat-candy-taken = Wyjmujesz z kapelusza garść cukierkowej kukurydzy.
gaze-glasses-looks-into = { CAPITALIZE($user) } zagląda do środka: { $container }.
gaze-glasses-looks-at = { CAPITALIZE($user) } patrzy na cel: { $target }.
spy-bug-message = \[Pluskwa { $frequency }\] { $speaker }: „{ $message }”
spy-bug-examine = Ukryta pluskwa nadaje na częstotliwości [color=yellow]{ $frequency }[/color].
spy-receiver-examine = Odbiera częstotliwość [color=yellow]{ $frequency }[/color].
spy-bug-frequency-verb = Ustaw częstotliwość
spy-bug-frequency-title = Częstotliwość
spy-bug-frequency-prompt = Częstotliwość ({ $min }-{ $max })
spy-bug-frequency-set = Częstotliwość ustawiona.
spy-bug-frequency-out-of-reach = Urządzenie jest poza zasięgiem.
spy-receiver-tuned = Dostrojono do częstotliwości { $frequency }.
spy-receiver-no-signal = Na tej częstotliwości nie ma pluskwy z kamerą.

# Tape recorder
tape-recorder-slot-name = kaseta
tape-recorder-playback = { $speaker }: „{ $text }”
tape-recorder-verb-stop = Zatrzymaj
tape-recorder-verb-record = Nagrywaj
tape-recorder-verb-play = Odtwórz
tape-recorder-verb-print = Drukuj zapis
tape-recorder-verb-wipe = Skasuj taśmę
tape-recorder-no-tape = Nie ma kasety.
tape-recorder-full = Taśma jest pełna.
tape-recorder-blank = Taśma jest pusta.
tape-recorder-recording = Nagrywanie.
tape-recorder-playing = Odtwarzanie.
tape-recorder-stopped = Zatrzymano.
tape-recorder-wiped = Taśma skasowana.
tape-recorder-print-cooldown = Drukarka nie jest jeszcze gotowa.
tape-recorder-transcript-line = \[{ $time }\] { $speaker }: { $text }

# Crime scene
evidence-bag-full = Woreczek jest już pełny.
evidence-bag-too-big = To nie zmieści się w woreczku: { $item }.
evidence-bag-creature = Woreczek jest na przedmioty, nie na stworzenia.
evidence-bag-packed = Dowód zapakowany: { $item }.
evidence-bag-empty = Opróżniasz woreczek.
evidence-bag-examine = W środku: [color=yellow]{ $item }[/color].
chalk-outline-start = { CAPITALIZE($user) } zaczyna obrysowywać zwłoki: { $target }.
chalk-outline-bad-surface = Nie da się tu rysować.
crime-barrier-limit = Projektor utrzyma najwyżej tyle barier: { $max }.
crime-barrier-blocked = Coś tu przeszkadza.
crime-barrier-cleared = Bariery gasną.
crime-zone-expired = Oznaczenie miejsca zbrodni gaśnie.
crime-zone-off = Wyłączasz oznaczenie miejsca zbrodni.
crime-zone-cooldown = Projektor się ładuje, zostało { $seconds } s.
crime-zone-no-floor = Nie ma tu podłogi do oznaczenia.
crime-zone-leave = Trwa oznaczanie miejsca zbrodni. Opuść ten obszar!
crime-zone-announcement = { $user } oznacza miejsce zbrodni: { $location }.

# Detective's board
detective-board-title = Tablica detektywa
detective-board-add-case = Dodaj sprawę
detective-board-rename-case = Zmień nazwę
detective-board-remove-case = Usuń sprawę
detective-board-confirm = Na pewno?
detective-board-color-red = Czerwony
detective-board-color-orange = Pomarańczowy
detective-board-color-yellow = Żółty
detective-board-color-green = Zielony
detective-board-color-blue = Niebieski
detective-board-color-violet = Fioletowy
detective-board-hint-no-case = Najpierw dodaj sprawę.
detective-board-hint = Użyj zdjęcia lub kartki na tablicy, żeby je przypiąć. Kartki przeciągasz myszą, a kliknięcie dwóch pinezek łączy je nitką lub rozłącza.
detective-board-hint-string = Kliknij pinezkę na drugim końcu nitki.
detective-board-pin-tooltip = Czerwona nitka
detective-board-look = Pokaż
detective-board-edit = Opis
detective-board-unpin = Odepnij
detective-board-describe = Opis dowodu
detective-board-name = Nazwa
detective-board-description = Opis
detective-board-no-case = Najpierw dodaj sprawę na tablicy.
detective-board-pinned = Przypięto do tablicy: { $item }.
detective-board-full = W tej sprawie nie ma już miejsca.

# Detective's revolver
detective-revolver-modify-start = Zaczynasz wzmacniać lufę.
detective-revolver-restore-start = Zaczynasz cofać modyfikacje.
detective-revolver-modified = Rewolwer przyjmuje teraz naboje .45 magnum. Nie do tego go zbudowano.
detective-revolver-restored = Rewolwer znów przyjmuje naboje .38 special.
detective-revolver-wrong-caliber = Zły kaliber.
detective-revolver-loaded = Najpierw rozładuj broń!
detective-revolver-misfire = { CAPITALIZE($gun) } wybucha ci w twarz!
detective-revolver-self-shot = { CAPITALIZE($gun) } wypala ci prosto w twarz!
detective-revolver-examine-modified = [color=orange]Lufa i komora wyglądają na przerobione.[/color]
detective-revolver-skin-category = Wygląd
detective-revolver-skin-standard = Domyślny
detective-revolver-skin-fitz = Fitz Special
detective-revolver-skin-police = Police Positive
detective-revolver-skin-blued = Stal oksydowana
detective-revolver-skin-stainless = Stal nierdzewna
detective-revolver-skin-gold = Złote wykończenie
detective-revolver-skin-leopard = Cętki lamparta
detective-revolver-skin-peacemaker = Rozjemca
detective-revolver-skin-panther = Czarna pantera

# Reagents
reagent-name-luminol = luminol
reagent-desc-luminol = Sprawia, że zmyta krew świeci. Lekko trujący.
reagent-name-silver-nitrate = azotan srebra
reagent-desc-silver-nitrate = Uwidacznia odciski palców na przedmiotach. Lekko trujący.
reagent-name-fingerprint-nanites = nanity daktyloskopijne
reagent-desc-fingerprint-nanites = Nanity, które po wypiciu zmieniają linie papilarne.
fingerprint-nanites-effect = Opuszki palców swędzą i pieką.
entity-effect-guidebook-rewrite-fingerprints =
    { $chance ->
        [1] Zmienia
       *[other] zmienić
    } odciski palców

# Uplink
uplink-spy-cig-pack-name = Paczka papierosów z pluskwą
uplink-spy-cig-pack-desc = Paczka papierosów z ukrytym mikrofonem i odbiornikiem w zestawie. Zostaw ją na stole i słuchaj.
