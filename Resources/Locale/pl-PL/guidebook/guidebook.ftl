guidebook-window-title = Podręcznik
guidebook-tab-popout-tooltip = Otwórz w nowym oknie
guidebook-tab-popout-disabled-tooltip = Nie można otworzyć ostatniej zakładki w nowym oknie
guidebook-placeholder-text = Wybierz wpis.
guidebook-placeholder-text-2 = Jeśli jesteś nowy, przejdź do "Jesteś nowy? Zacznij tutaj!"
guidebook-filter-placeholder-text = Filtruj elementy
guidebook-toc-header = Spis treści
guidebook-parser-error = Błąd przetwarzania
guidebook-error-message = Komunikat błędu
guidebook-monkey-unspin = Zatrzymaj małpę
guidebook-monkey-disco = Dyskotekowa małpa
guidebook-nested-effect-description =
    { $chance ->
        [1] { $effect }
       *[other] Ma { NATURALPERCENT($chance, 2) } szans, by { $effect }
    }{ $conditionCount ->
        [0] .
       *[other] { " " }gdy { $conditions }.
    }
