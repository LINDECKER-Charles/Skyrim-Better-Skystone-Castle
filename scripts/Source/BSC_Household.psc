ScriptName BSC_Household Extends Quest
{Everyone who lives in the castle, and its accounts. The staff is paid once, when hired: the guests are the ones who bring gold in.
Nothing runs from day to day: the days gone by are settled at once when the player looks at the accounts or opens the strongbox, and
before anyone comes or goes.}

BSC_Purchase[] Property Staff Auto
{All of them are of the type BSC_Person.}
BSC_GuestRoom[] Property Rooms Auto
BSC_Person Property Entertainer Auto
{Once hired, the guests pay a higher rent.}
Int Property EntertainerBonus = 25 Auto
{Percentage added to the rents.}
BSC_Person[] Property Caterers Auto
{They sell food and drink to the guests: each one hired brings in an equal share of what the guests can spend.}
ObjectReference Property Strongbox Auto
{Everything the guests pay comes in there.}
ObjectReference Property GiftChest Auto
Int Property MostGiftDays = 7 AutoReadOnly Hidden

; What came in since the accounts were last read.
Int Property Rented = 0 Auto Hidden
Int Property Tipped = 0 Auto Hidden
Int Property Sold = 0 Auto Hidden

; Day of the last account, below 0 before the first one.
Int SettledDay = -1
; One account at a time: every call to another script lets a second one in.
Bool Settling = False

; Also asked before anyone comes or goes: the days gone by are settled with the people who were there.
Function Settle()
	; Never for long: a script that was killed halfway would hold the accounts forever.
	Int Tries = 50
	While Settling && Tries > 0
		Tries -= 1
		Utility.WaitMenuMode(0.1)
	EndWhile
	Settling = True

	Int Today = Math.Floor(Utility.GetCurrentGameTime())
	Int Days = Today - SettledDay
	If SettledDay < 0
		Days = 0
	EndIf
	SettledDay = Today

	If Days > 0
		CollectGifts(Days)
		Int Rent = DailyRents() * Days
		Int Tip = Tips(Days)
		Int Sale = DailySales() * Days
		Receive(Rent + Tip + Sale)
		Rented += Rent
		Tipped += Tip
		Sold += Sale
	EndIf
	Settling = False
EndFunction

Function Receive(Int aiGold)
	If aiGold > 0
		Strongbox.AddItem(BSC_Purse.Gold(), aiGold, True)
	EndIf
EndFunction

; A dish is on the table: every guest pays for their plate what they usually spend in a day.
Function SellMeal()
	Int Sale = GuestSpending()
	Receive(Sale)
	Sold += Sale
EndFunction

Function CloseAccounts()
	Rented = 0
	Tipped = 0
	Sold = 0
EndFunction

Int Function DailyRents()
	Int Total = 0
	Int Index = Rooms.Length
	While Index > 0
		Index -= 1
		Total += Rooms[Index].Rent()
	EndWhile
	Return Raise(Total)
EndFunction

; The rents of a day, with what the entertainer adds.
Int Function Raise(Int aiRents)
	If Entertainer.IsOwned()
		Return aiRents + aiRents * EntertainerBonus / 100
	EndIf
	Return aiRents
EndFunction

Int Function DailySales()
	Return Sell(GuestSpending())
EndFunction

; The part of what the guests would spend in a day that finds a seller.
Int Function Sell(Int aiSpending)
	Int Selling = 0
	Int Index = Caterers.Length
	While Index > 0
		Index -= 1
		Selling += Caterers[Index].IsOwned() as Int
	EndWhile
	Return aiSpending * Selling / Caterers.Length
EndFunction

; What the guests spend on food and drink in a day, when they find everything they want.
Int Function GuestSpending()
	Int Total = 0
	Int Index = Rooms.Length
	While Index > 0
		Index -= 1
		Total += Rooms[Index].Spending()
	EndWhile
	Return Total
EndFunction

Int Function Tips(Int aiDays)
	Int Total = 0
	Int Index = Rooms.Length
	While Index > 0
		Index -= 1
		Total += Rooms[Index].Tip(aiDays)
	EndWhile
	Return Total
EndFunction

; None for a guest, or for anyone else.
BSC_Person Function FindPerson(Actor akWho)
	BSC_Person Found = FindIn(Staff, akWho)
	BSC_TableService Service = BSC_TableService.Get()
	If !Found && Service
		Found = FindIn(Service.Staff, akWho)
	EndIf
	Return Found
EndFunction

BSC_Person Function FindIn(BSC_Purchase[] akStaff, Actor akWho)
	Int Index = akStaff.Length
	While Index > 0
		Index -= 1
		BSC_Person Member = akStaff[Index] as BSC_Person
		If Member && Member.Who == akWho
			Return Member
		EndIf
	EndWhile
	Return None
EndFunction

; The contracts of the dead end, and their pages come back on the boards.
Function StrikeTheDead()
	StrikeFrom(Staff)
	BSC_TableService Service = BSC_TableService.Get()
	If Service
		StrikeFrom(Service.Staff)
	EndIf
EndFunction

Function StrikeFrom(BSC_Purchase[] akStaff)
	Int Index = akStaff.Length
	While Index > 0
		Index -= 1
		BSC_Person Member = akStaff[Index] as BSC_Person
		If Member && Member.IsHired() && Member.Who.IsDead()
			Member.EndByDeath()
		EndIf
	EndWhile
EndFunction

Int Function CountStaff()
	Int Total = 0
	Int Index = Staff.Length
	While Index > 0
		Index -= 1
		Total += Staff[Index].IsOwned() as Int
	EndWhile
	; The household of a save made before the table service does not list its new waitress.
	BSC_TableService Service = BSC_TableService.Get()
	If Service
		Total += Service.CountHiredBeyond(Staff)
	EndIf
	Return Total
EndFunction

Int Function CountGuests()
	Int Total = 0
	Int Index = Rooms.Length
	While Index > 0
		Index -= 1
		Total += (Rooms[Index].Current() >= 0) as Int
	EndWhile
	Return Total
EndFunction

Function CollectGifts(Int aiDays)
	If aiDays > MostGiftDays
		aiDays = MostGiftDays
	EndIf
	Int Index = Rooms.Length
	While Index > 0
		Index -= 1
		Rooms[Index].LeaveGifts(GiftChest, aiDays)
	EndWhile
EndFunction

; The meal is on the table, or was just cleared: everyone reconsiders what to do.
Function Reconsider()
	Int Index = Rooms.Length
	While Index > 0
		Index -= 1
		Rooms[Index].Reconsider()
	EndWhile

	Index = Staff.Length
	While Index > 0
		Index -= 1
		If Staff[Index].IsOwned()
			(Staff[Index] as BSC_Person).Who.EvaluatePackage()
		EndIf
	EndWhile
EndFunction

Function ApplyRooms()
	Int Index = Rooms.Length
	While Index > 0
		Index -= 1
		Rooms[Index].Apply()
	EndWhile
EndFunction

Function StartOver()
	Int Index = Rooms.Length
	While Index > 0
		Index -= 1
		Rooms[Index].Clear()
	EndWhile
	CloseAccounts()
EndFunction
