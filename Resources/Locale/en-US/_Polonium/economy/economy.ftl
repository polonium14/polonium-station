bank-card-examine-account = It opens personal bank account [color=yellow]{ $number }[/color].

personal-bank-briefing = Personal bank account: { $number }, PIN: { $pin }.

payday-radio-shortfall = Payroll: not enough funds on "{ $account }", salaries were paid at { $percent }%.

payday-central-command = Central Command

paid-vending-no-account = You need an ID card with a bank account to pay here.
paid-vending-insufficient-funds = Not enough money: this costs { $price } spesos and you have { $balance }.
paid-vending-paid = Paid { $price } spesos.
paid-vending-frozen = Your account is frozen, so it can't pay.
paid-vending-cash-busy = Someone else's cash is in the machine.
paid-vending-pay-first = Put cash into the machine or tap your ID card on it first.
paid-vending-not-enough-cash = Not enough cash: this costs { $price } spesos and the machine holds { $credit }.
paid-vending-paid-cash = Paid { $price } spesos in cash, { $credit } left in the machine.
paid-vending-card-tapped = Paying by card from account { $number }.
paid-vending-card-gone = You no longer have the card you tapped. Tap it again or pay with cash.
paid-vending-slot-cash = cash
paid-vending-examine-credit = There are [color=yellow]{ $amount } spesos[/color] in the machine.
paid-vending-eject-cash = Return change
paid-vending-screen-card = PAYING BY CARD
paid-vending-screen-cash = PAYING IN CASH
paid-vending-screen-pay = CASH OR CARD
paid-vending-screen-credit = CASH: { $amount }
vending-machine-keypad-price = { $price } sp
vending-machine-keypad-price-tooltip = Price: { $price } spesos, paid with your ID card.

payment-terminal-window-title = Payment terminal
payment-terminal-cancel-button = Cancel
payment-terminal-ok-button = OK
payment-terminal-unlink-button = Unlink
payment-terminal-key-clear = CLR
payment-terminal-key-back = DEL
payment-terminal-screen-owner = TO: { $owner }
payment-terminal-screen-unlinked = NOT LINKED
payment-terminal-screen-amount = { $amount } sp
payment-terminal-screen-typing = AMOUNT
payment-terminal-screen-idle = ENTER AMOUNT
payment-terminal-screen-tap-to-link = TAP A CARD TO LINK
payment-terminal-screen-tap = TAP A CARD
payment-terminal-screen-pay-pin = PAY { $amount } SP: ENTER PIN
payment-terminal-screen-customer-pin = { $customer } IS ENTERING THE PIN…
payment-terminal-screen-paid = PAID: { $customer }
payment-terminal-screen-link-pin = ENTER PIN TO LINK
payment-terminal-screen-customer-linking = { $customer } IS LINKING…
payment-terminal-screen-unlink-tap = TAP THE OWNER'S CARD
payment-terminal-screen-unlink-pin = ENTER PIN TO UNLINK
payment-terminal-screen-customer-unlinking = { $customer } IS UNLINKING…
payment-terminal-no-account = This card has no bank account.
payment-terminal-busy = Someone else is paying with this terminal.
payment-terminal-no-amount = Type in the amount first.
payment-terminal-hold-to-type = Hold the terminal in your hand to type in the amount.
payment-terminal-not-owner = This is not the card of the terminal's owner.
payment-terminal-invalid-amount = Enter an amount from 1 to { $max } spesos.
payment-terminal-linked = The terminal now pays into your account.
payment-terminal-unlinked = The terminal is no longer linked to your account.
payment-terminal-reset = You reset the terminal. It is no longer linked to any account.
payment-receipt-brand = Nanotrasen
payment-receipt-title = Card payment receipt
payment-receipt-number = No. { $number }
payment-receipt-seller = Paid to
payment-receipt-customer = Paid by
payment-receipt-paid = Amount paid
payment-receipt-amount = { $amount } spesos

private-order-approver = NanoBank
private-order-radio = Privately paid order: { $product } for { $buyer }. The crate is waiting at the trade station.
private-order-error-unavailable = This product can't be ordered privately.
private-order-error-reason-too-long = The reason is too long.
private-order-error-no-cargo = This station takes no cargo orders.
private-order-error-no-pallet = There is no free pallet at the trade station. Try again once Cargo has taken the crates.

economy-round-end-header = [bold]Economy[/bold]
economy-round-end-salaries = - salaries paid: {$amount} spesos
economy-round-end-spending = - spent in vending machines: {$vending} spesos, on private orders: {$orders} spesos, through payment terminals: {$terminals} spesos
economy-round-end-slot-machines = - one-armed bandits took {$stakes} spesos and paid out {$payouts} spesos
economy-round-end-tourists = - robot tourists paid {$amount} spesos
economy-round-end-richest-header = - richest at the end of the round:
economy-round-end-richest = {"  "}{$place}. {$name} ({$job}): {$balance} spesos
economy-round-end-unknown-job = unknown job

accounting-console-window-title = Accounting console
accounting-console-tab-title = Accounting
funding-allocation-tab-title = Allocation
accounting-console-welcome-title = Crew accounts
accounting-console-welcome-hint = Hold the ID card of a department head or the Head of Personnel, or keep it in your PDA.
accounting-console-no-access = No access
accounting-console-card = {$name} · {$job}
accounting-console-admin-signature = Central Command
accounting-console-full-access = full access
accounting-console-account-sub = {$job} · account {$number}
accounting-console-frozen-tag = FROZEN
accounting-console-amount = {$amount} spesos
accounting-console-tile-balance = Balance
accounting-console-tile-salary = Salary
accounting-console-tile-advance = Advance owed
accounting-console-tile-status = Status
accounting-console-salary-value = {$amount} spesos ({$percent}%)
accounting-console-status-active = Active
accounting-console-status-frozen = Frozen
accounting-console-section-salary = Salary
accounting-console-section-advance = Advance
accounting-console-section-freeze = Freezing
accounting-console-salary-preview = = {$amount} spesos per payday
accounting-console-salary-apply = Confirm
accounting-console-freeze-confirm = Sure? Freeze
accounting-console-freeze-hint = A frozen account can't pay and gets no salary.
accounting-console-search-placeholder = Name or account number
accounting-console-no-selection = No account chosen.
accounting-console-multiplier = {$percent}%
accounting-console-advance-placeholder = Advance amount
accounting-console-advance-button = Pay advance
accounting-console-freeze-button = Freeze account
accounting-console-unfreeze-button = Unfreeze account
accounting-console-hint-own = You can't change the account of your own ID card.
accounting-console-hint-fixed = Central Command sets this salary; it can't be changed or advanced here.
accounting-console-hint-central-command-advance = Central Command pays this salary, so no department gives an advance on it.
accounting-console-hint-advance = An advance is at most one salary ({$max} spesos), paid by the department and taken back from the next paydays.
accounting-console-history-header = History
accounting-console-error-access = The ID card in the console has no access.
accounting-console-error-no-account = There is no such account on this station.
accounting-console-error-own = You can't change the account of your own ID card.

guide-entry-economy = Economy

command-description-personalbank-list =
    Returns every personal bank account.
command-description-personalbank-get =
    Returns the personal bank account with the given number.
command-description-personalbank-adjust =
    Adds the given amount to the personal bank accounts, or removes it when negative.
command-description-personalbank-set =
    Sets the balance of the personal bank accounts.
command-description-personalbank-unlock =
    Lifts the PIN lockout of the personal bank accounts.
command-description-personalbank-resetpin =
    Gives the personal bank accounts new random PINs.
command-error-personalbank-out-of-range = The balance of account {$number} would go out of range.

atm-window-title = ATM
atm-card-slot = ID card
atm-insert-card = Insert ID card
atm-insert-header = Welcome
atm-insert-hint = Insert an ID card to begin.
atm-pin-header = Enter your PIN
atm-link-header = Link an account
atm-account-number = Account { $number }
atm-cancel-button = Cancel
atm-attempts = Attempts left before the lock: { $attempts }
atm-retained = Card kept until { $time }.
atm-menu-withdraw = Withdraw cash
atm-menu-fines = Fines ({ $count })
atm-menu-history = Account history
atm-end-button = End transaction
atm-back-button = Back
atm-fines-none = No fines to pay.
atm-link-hint = Enter the account number and PIN to link your account to this ID card. Your old card will stop working.
atm-account-number-placeholder = Account number
atm-pin-placeholder = PIN
atm-amount-placeholder = Amount
atm-link-button = Link
atm-unlock-button = Enter
atm-frozen = The account is frozen: no cash can be withdrawn.
atm-withdraw-header = Withdraw cash
atm-preset-button = { $amount }
atm-all-button = All
atm-withdraw-button = Withdraw
atm-deposit-hint = Use spesos on the ATM to pay them in.
atm-fines-header = Fines to pay
atm-history-header = History

atm-popup-broken = The ATM is broken.
atm-popup-busy = Someone is already using this ATM.
atm-popup-card-dropped = The ATM pushed the card out.
atm-popup-login-first = Log in with your PIN at the ATM first.
atm-popup-not-working = The ATM doesn't work.
atm-popup-deposited = Paid in { $amount } spesos.
atm-popup-deposit-refused = The ATM doesn't accept this.
atm-popup-withdrawn = Withdrew { $amount } spesos.
atm-popup-linked = The account is now linked to this ID card.
atm-popup-fine-paid = Fine paid.

atm-error-not-working = The ATM doesn't work.
atm-error-retained = The ATM keeps the card until the lock ends.
atm-error-no-account = This ID card opens no bank account.
atm-error-no-card = Insert an ID card first.
atm-error-locked = Enter the PIN first.
