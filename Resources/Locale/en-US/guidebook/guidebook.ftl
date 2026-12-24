guidebook-window-title = Guidebook
guidebook-tab-popout-tooltip = Open in new window
guidebook-tab-popout-disabled-tooltip = Cannot pop out the last tab
guidebook-placeholder-text = Select an entry.
guidebook-placeholder-text-2 = If you're new, head over to "New? Start here!"
guidebook-filter-placeholder-text = Filter items
guidebook-toc-header = Table of Contents

guidebook-parser-error = Parser Error
guidebook-error-message = Error Message

guidebook-monkey-unspin = Unspin Monkey
guidebook-monkey-disco = Disco Monkey

guidebook-nested-effect-description =
    {$chance ->
        [1] { $effect }
        *[other] Has a { NATURALPERCENT($chance, 2) } chance to { $effect }
    }{ $conditionCount ->
        [0] .
        *[other] {" "}when { $conditions }.
    }
