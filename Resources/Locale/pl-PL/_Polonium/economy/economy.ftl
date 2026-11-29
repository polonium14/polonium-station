bank-card-examine-account = Otwiera osobiste konto bankowe [color=yellow]{ $number }[/color].

personal-bank-briefing = Osobiste konto bankowe: { $number }, PIN: { $pin }.

payday-radio-shortfall = Księgowość: za mało środków na koncie „{ $account }”, pensje wypłacono w { $percent }%.

payday-central-command = Centralne Dowództwo

paid-vending-no-account = Żeby tu zapłacić, potrzebujesz karty ID z kontem bankowym.
paid-vending-insufficient-funds = Za mało pieniędzy: to kosztuje { $price } spesos, a masz { $balance }.
paid-vending-paid = Zapłacono { $price } spesos.
vending-machine-keypad-price = { $price } sp
vending-machine-keypad-price-tooltip = Cena: { $price } spesos, płatne kartą ID.

payment-terminal-window-title = Terminal płatniczy
payment-terminal-owner = Wpłaty trafiają na konto [color=yellow]{ $owner }[/color].
payment-terminal-unlinked-label = Nieprzypięty do żadnego konta.
payment-terminal-amount = Do zapłaty: [color=yellow]{ $amount } spesos[/color]
payment-terminal-pin-placeholder = PIN
payment-terminal-amount-placeholder = Kwota
payment-terminal-link-button = Przypnij do mojego konta
payment-terminal-set-amount-button = Ustaw kwotę
payment-terminal-unlink-button = Odepnij
payment-terminal-pay-button = Zapłać { $amount } spesos
payment-terminal-hint-no-card = Włóż kartę ID z kontem bankowym do PDA albo weź ją do ręki.
payment-terminal-hint-owner = Ustaw kwotę, najwyżej { $max } spesos. Klient płaci kartą ID i PIN-em.
payment-terminal-hint-customer = Sprawdź kwotę i odbiorcę, zanim podasz PIN.
payment-terminal-hint-unlinked = Podaj PIN, żeby wpłaty z tego terminala trafiały na twoje konto.
payment-terminal-no-account = Potrzebujesz karty ID z kontem bankowym.
payment-terminal-not-owner = Tylko właściciel tego terminala może to zrobić.
payment-terminal-already-linked = Ten terminal jest już przypięty do konta.
payment-terminal-invalid-amount = Podaj kwotę od 0 do { $max } spesos.
payment-terminal-nothing-to-pay = Nie ma nic do zapłaty.
payment-terminal-linked = Wpłaty z terminala trafiają teraz na twoje konto.
payment-terminal-unlinked = Terminal nie jest już przypięty do twojego konta.
payment-terminal-reset = Zresetowano terminal. Nie jest już przypięty do żadnego konta.
payment-terminal-paid = Zapłacono { $amount } spesos dla { $owner }.

private-order-approver = NanoBank
private-order-radio = Opłacone prywatnie zamówienie: { $product } dla { $buyer }. Skrzynia czeka na stacji handlowej.
private-order-error-unavailable = Tego produktu nie można zamówić prywatnie.
private-order-error-reason-too-long = Powód jest za długi.
private-order-error-no-cargo = Ta stacja nie przyjmuje zamówień cargo.
private-order-error-no-pallet = Na stacji handlowej nie ma wolnej palety. Spróbuj ponownie, gdy Cargo zabierze skrzynie.

economy-round-end-header = [bold]Ekonomia[/bold]
economy-round-end-salaries = - wypłacone pensje: {$amount} spesos
economy-round-end-spending = - wydatki w automatach: {$vending} spesos, na zamówienia prywatne: {$orders} spesos, terminalami: {$terminals} spesos
economy-round-end-slot-machines = - jednoręcy bandyci przyjęli {$stakes} spesos i wypłacili {$payouts} spesos
economy-round-end-richest-header = - najbogatsi na koniec rundy:
economy-round-end-richest = {"  "}{$place}. {$name} ({$job}): {$balance} spesos
economy-round-end-unknown-job = nieznana praca

guide-entry-economy = Ekonomia

command-description-personalbank-list =
    Zwraca wszystkie osobiste konta bankowe.
command-description-personalbank-get =
    Zwraca osobiste konto bankowe o podanym numerze.
command-description-personalbank-adjust =
    Dodaje podaną kwotę do osobistych kont bankowych albo ją odejmuje, gdy jest ujemna.
command-description-personalbank-set =
    Ustawia saldo osobistych kont bankowych.
command-description-personalbank-unlock =
    Zdejmuje blokadę PIN-u z osobistych kont bankowych.
command-description-personalbank-resetpin =
    Nadaje osobistym kontom bankowym nowe, losowe PIN-y.
