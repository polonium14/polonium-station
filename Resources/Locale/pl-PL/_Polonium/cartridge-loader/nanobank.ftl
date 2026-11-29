nanobank-program-name = NanoBank

nanobank-no-card = Włóż kartę ID do PDA.
nanobank-link-hint = Ta karta ID nie otwiera żadnego konta. Wpisz numer konta i PIN, żeby przypiąć do niej swoje konto. Stara karta przestanie działać.
nanobank-account-number-placeholder = Numer konta
nanobank-pin-placeholder = PIN
nanobank-amount-placeholder = Kwota
nanobank-link-button = Przypnij
nanobank-lookup-button = Sprawdź
nanobank-transfer-button = Wyślij
nanobank-withdraw-button = Wypłać
nanobank-tab-account = Konto
nanobank-tab-shop = Zakupy

nanobank-account = [bold]{ $owner }[/bold], konto { $number }
nanobank-balance = Saldo: [color=yellow]{ $balance } spesos[/color]
nanobank-salary = Pensja: { $salary } spesos, następna wypłata o { $time }
nanobank-salary-not-started = Pensja: { $salary } spesos, wypłaty ruszą z początkiem rundy
nanobank-locked = [color=red]Zablokowane po błędnych PIN-ach do { $time }.[/color]
nanobank-frozen = [color=red]Kierownik Personelu zamroził to konto: nie płaci i nie dostaje pensji.[/color]
nanobank-advance-owed = Zaliczka do spłaty z najbliższych wypłat: {$amount} spesos
nanobank-fines-header = Mandaty do zapłaty
nanobank-fine = [color=yellow]{$amount} spesos[/color]: {$reason} ({$issuer})
nanobank-fine-pay-button = Zapłać {$amount}
nanobank-recipient = Odbiorca: { $name }
nanobank-recipient-not-found = Nie ma konta o tym numerze.

nanobank-transfer-header = Przelew
nanobank-withdraw-header = Wypłata gotówki
nanobank-deposit-hint = Użyj spesos na PDA, żeby je wpłacić.

nanobank-shop-hint = Skrzynię przywiezie Cargo. Bez zwrotów.
nanobank-shop-search-placeholder = Szukaj
nanobank-shop-category-all = Wszystkie
nanobank-shop-price = { $price } spesos
nanobank-shop-empty = Nic nie pasuje do wyszukiwania.
nanobank-shop-product = [bold]{ $name }[/bold]
nanobank-shop-price-line = Cena: [color=yellow]{ $price } spesos[/color]
nanobank-shop-balance-after = { $enough ->
    [true] Saldo po zakupie: { $balance } spesos
    *[false] [color=red]Za mało pieniędzy na koncie.[/color]
}
nanobank-shop-reason-placeholder = Powód (opcjonalnie)
nanobank-shop-pay-button = Zapłać { $price } spesos
nanobank-shop-cancel-button = Wróć
nanobank-shop-confirm-hint = Na wydruku przy skrzyni będzie twoje imię i powód.

nanobank-history-header = Historia
nanobank-history-empty = Brak transakcji.
nanobank-history-amount = { $positive ->
    [true] [color=green]+{ $amount }[/color]
    *[false] [color=red]{ $amount }[/color]
}

nanobank-history-opened = Otwarcie konta
nanobank-history-salary = { $percent ->
    [100] Pensja ({ $counterparty })
    *[other] Pensja ({ $counterparty }, { $percent }%)
}
nanobank-history-salary-missed = Brak pensji: za mało środków ({ $counterparty })
nanobank-history-transfer-in = Przelew przychodzący: { $counterparty }
nanobank-history-transfer-out = Przelew wychodzący: { $counterparty }
nanobank-history-cash-deposit = Wpłata gotówki
nanobank-history-cash-withdrawal = Wypłata gotówki
nanobank-history-card-linked = Przypięcie do nowej karty ID
nanobank-history-pin-lockout = [color=red]Blokada po błędnych PIN-ach[/color]
nanobank-history-admin = Korekta Centralnego Dowództwa
nanobank-history-purchase = Zakup: { $counterparty }
nanobank-history-private-order = Zamówienie: { $counterparty }
nanobank-history-salary-changed = Pensja ustawiona na {$percent}% przez: {$counterparty}
nanobank-history-frozen = [color=red]Konto zamrożone przez: {$counterparty}[/color]
nanobank-history-unfrozen = Konto odmrożone przez: {$counterparty}
nanobank-history-advance = Zaliczka na pensję od: {$counterparty}
nanobank-history-advance-repaid = Spłata zaliczki z pensji
nanobank-history-fine-issued = [color=red]Mandat: {$counterparty}[/color]
nanobank-history-fine-paid = Zapłacony mandat: {$counterparty}
nanobank-history-fine-cancelled = Anulowany mandat: {$counterparty}
nanobank-history-unknown = Nieznana transakcja

nanobank-popup-no-account = Ta karta ID nie otwiera żadnego konta bankowego.
nanobank-popup-deposited = Wpłacono { $amount } spesos.
nanobank-popup-deposit-refused = PDA tego nie przyjmuje.
nanobank-popup-transferred = Wysłano { $amount } spesos.
nanobank-popup-withdrawn = Wypłacono { $amount } spesos.
nanobank-popup-linked = Konto jest teraz przypięte do tej karty ID.
nanobank-popup-fine-paid = Zapłacono mandat.
nanobank-popup-ordered = Zamówiono: { $product }. Skrzynia czeka na stacji handlowej.

nanobank-error-invalid-amount = Podaj kwotę większą od zera.
nanobank-error-insufficient-funds = Za mało pieniędzy na koncie.
nanobank-error-no-recipient = Nie ma konta o tym numerze.
nanobank-error-same-account = Nie możesz przelać pieniędzy na to samo konto.
nanobank-error-too-fast = Odczekaj chwilę przed kolejnym przelewem.
nanobank-error-locked = Konto jest zablokowane po błędnych PIN-ach.
nanobank-error-locked-now = Błędny PIN. Konto zostało na chwilę zablokowane.
nanobank-error-wrong-pin = Błędny PIN.
nanobank-error-card-in-use = Ta karta ID otwiera już konto.
nanobank-error-frozen = Konto jest zamrożone.
nanobank-error-fixed-salary = Tę pensję ustala Centralne Dowództwo.
nanobank-error-advance-outstanding = Poprzednia zaliczka nie jest jeszcze spłacona.
nanobank-error-department-short = Dział ma na to za mało pieniędzy.
nanobank-error-unknown = Operacja się nie powiodła.
