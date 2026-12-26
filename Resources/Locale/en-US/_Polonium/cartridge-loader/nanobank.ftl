nanobank-program-name = NanoBank

nanobank-no-card = Insert an ID card into the PDA.
nanobank-no-account = This ID card opens no account. Link your account to it at an ATM: insert the card, then enter the account number and PIN.
nanobank-account-number-placeholder = Account number
nanobank-pin-placeholder = PIN
nanobank-amount-placeholder = Amount
nanobank-transfer-button = Send
nanobank-tab-account = Account
nanobank-tab-shop = Shopping

nanobank-login-button = Log in
nanobank-login-attempts = Attempts left before the lock: { $attempts }
nanobank-login-locked = Locked until { $time }.
nanobank-login-frozen = The account is frozen.
nanobank-balance-caption = Balance
nanobank-amount = { $amount } spesos
nanobank-fine-details = {$reason} · issued by {$issuer} · pay by {$deadline}
nanobank-fine-pay = Pay
nanobank-history-signed-amount = { $positive ->
    [true] +{ $amount }
    *[false] { $amount }
}
nanobank-shop-price-caption = Price
nanobank-shop-balance-after-caption = Balance after buying
nanobank-shop-not-enough = Not enough money

nanobank-salary = Salary: { $salary } spesos, next payday at { $time }
nanobank-salary-not-started = Salary: { $salary } spesos, paydays start with the round
nanobank-frozen = The Head of Personnel froze this account: it can't pay and gets no salary.
nanobank-advance-owed = Advance to pay back from the next paydays: {$amount} spesos
nanobank-fines-header = Fines to pay
nanobank-recipient = Recipient: { $name }
nanobank-recipient-not-found = No account with this number.

nanobank-transfer-header = Transfer
nanobank-cash-hint = Cash is withdrawn and paid in at an ATM.

nanobank-shop-hint = Cargo delivers the crate. No refunds.
nanobank-shop-search-placeholder = Search
nanobank-shop-category-all = All
nanobank-currency = spesos
nanobank-shop-empty = Nothing matches the search.
nanobank-shop-reason-placeholder = Reason (optional)
nanobank-shop-pay-button = Pay { $price } spesos
nanobank-shop-cancel-button = Back
nanobank-shop-confirm-hint = The slip on the crate shows your name and the reason.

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
nanobank-history-admin-unlock = Unlocked by Central Command
nanobank-history-intake-bonus = Bluespace NFZ bonus: {$counterparty}
nanobank-history-purchase = Purchase: { $counterparty }
nanobank-history-private-order = Order: { $counterparty }
nanobank-history-salary-changed = Salary set to {$percent}% by {$counterparty}
nanobank-history-frozen = [color=red]Account frozen by {$counterparty}[/color]
nanobank-history-unfrozen = Account unfrozen by {$counterparty}
nanobank-history-advance = Salary advance from {$counterparty}
nanobank-history-advance-repaid = Advance paid back from the salary
nanobank-history-fine-issued = [color=red]Fine: {$counterparty}[/color]
nanobank-history-fine-paid = Fine paid: {$counterparty}
nanobank-history-fine-cancelled = Fine cancelled: {$counterparty}
nanobank-history-fine-expired = [color=red]Fine expired unpaid: {$counterparty}[/color]
nanobank-history-card-payment = Card payment: {$counterparty}
nanobank-history-card-sale = Card sale: {$counterparty}
nanobank-history-unknown = Unknown transaction

nanobank-popup-transferred = Sent { $amount } spesos.
nanobank-popup-fine-paid = Fine paid.
nanobank-popup-ordered = Ordered { $product }. The crate is waiting at the trade station.

nanobank-error-invalid-amount = Enter an amount above zero.
nanobank-error-insufficient-funds = Not enough money on the account.
nanobank-error-no-recipient = No account with this number.
nanobank-error-same-account = You can't send money to the same account.
nanobank-error-too-fast = Wait a moment before the next transfer.
nanobank-error-locked = The account is locked after wrong PINs.
nanobank-error-locked-now = Wrong PIN. The account is now locked for a while.
nanobank-error-wrong-pin = Wrong PIN.
nanobank-error-card-in-use = This ID card already opens an account.
nanobank-error-frozen = The account is frozen.
nanobank-error-fixed-salary = Central Command sets this salary.
nanobank-error-advance-outstanding = The previous advance isn't paid back yet.
nanobank-error-department-short = The department has too little money for that.
nanobank-error-unknown = The operation failed.

nanobank-notification-transfer-in = Incoming transfer: +{ $amount } spesos from { $counterparty }.
nanobank-notification-salary = { $percent ->
    [100] Payday: +{ $amount } spesos ({ $counterparty }).
    *[other] Payday: +{ $amount } spesos ({ $counterparty }, { $percent }% of the salary).
}
nanobank-notification-bonus = Bonus: +{ $amount } spesos from { $counterparty }.
nanobank-notification-contract-reward = Contract reward "{ $counterparty }": +{ $amount } spesos.
nanobank-notification-card-sale = Card payment received: +{ $amount } spesos from { $counterparty }.
