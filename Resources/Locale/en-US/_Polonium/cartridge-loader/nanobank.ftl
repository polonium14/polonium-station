nanobank-program-name = NanoBank

nanobank-no-card = Insert an ID card into the PDA.
nanobank-link-hint = This ID card opens no account. Enter the account number and PIN to link your account to it. Your old card will stop working.
nanobank-account-number-placeholder = Account number
nanobank-pin-placeholder = PIN
nanobank-amount-placeholder = Amount
nanobank-link-button = Link
nanobank-lookup-button = Check
nanobank-transfer-button = Send
nanobank-withdraw-button = Withdraw

nanobank-account = [bold]{ $owner }[/bold], account { $number }
nanobank-balance = Balance: [color=yellow]{ $balance } spesos[/color]
nanobank-salary = Salary: { $salary } spesos, next payday at { $time }
nanobank-salary-not-started = Salary: { $salary } spesos, paydays start with the round
nanobank-locked = [color=red]Locked after wrong PINs until { $time }.[/color]
nanobank-recipient = Recipient: { $name }
nanobank-recipient-not-found = No account with this number.

nanobank-transfer-header = Transfer
nanobank-withdraw-header = Withdraw cash
nanobank-deposit-hint = Use spesos on the PDA to pay them in.
nanobank-history-header = History
nanobank-history-empty = No transactions yet.
nanobank-history-amount = { $positive ->
    [true] [color=green]+{ $amount }[/color]
    *[false] [color=red]{ $amount }[/color]
}

nanobank-history-opened = Account opened
nanobank-history-salary = { $percent ->
    [100] Salary ({ $counterparty })
    *[other] Salary ({ $counterparty }, { $percent }%)
}
nanobank-history-salary-missed = No salary: not enough funds ({ $counterparty })
nanobank-history-transfer-in = Incoming transfer: { $counterparty }
nanobank-history-transfer-out = Outgoing transfer: { $counterparty }
nanobank-history-cash-deposit = Cash paid in
nanobank-history-cash-withdrawal = Cash withdrawn
nanobank-history-card-linked = Linked to a new ID card
nanobank-history-pin-lockout = [color=red]Locked after wrong PINs[/color]
nanobank-history-admin = Correction by Central Command
nanobank-history-purchase = Purchase: { $counterparty }
nanobank-history-unknown = Unknown transaction

nanobank-popup-no-account = This ID card opens no bank account.
nanobank-popup-deposited = Paid in { $amount } spesos.
nanobank-popup-deposit-refused = The PDA doesn't accept this.
nanobank-popup-transferred = Sent { $amount } spesos.
nanobank-popup-withdrawn = Withdrew { $amount } spesos.
nanobank-popup-linked = The account is now linked to this ID card.

nanobank-error-invalid-amount = Enter an amount above zero.
nanobank-error-insufficient-funds = Not enough money on the account.
nanobank-error-no-recipient = No account with this number.
nanobank-error-same-account = You can't send money to the same account.
nanobank-error-too-fast = Wait a moment before the next transfer.
nanobank-error-locked = The account is locked after wrong PINs.
nanobank-error-locked-now = Wrong PIN. The account is now locked for a while.
nanobank-error-wrong-pin = Wrong PIN.
nanobank-error-card-in-use = This ID card already opens an account.
nanobank-error-unknown = The operation failed.
