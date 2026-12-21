ScriptName BSC_Household Extends Quest
{Everyone who lives in the castle, and its accounts. Nothing runs from day to day: the days gone by are settled at once when
the player looks at the accounts, opens the strongbox or asks the staff for something.}

BSC_Purchase[] Property Staff Auto
{All of them are of the type BSC_Person.}
BSC_GuestRoom[] Property Rooms Auto
BSC_Person Property Entertainer Auto
{Once hired, the guests pay more.}
Int Property EntertainerBonus = 25 Auto
{Percentage added to the rents.}
ObjectReference Property Strongbox Auto
{The rents come in there and the wages go out of it. The player may add to it, or take from it.}
ObjectReference Property GiftChest Auto
Message Property UnpaidMessage Auto
{Receives the wages owed.}
Int Property MostDaysOwed = 7 AutoReadOnly Hidden
{The staff stops working long before that: the debt does not grow any further.}
Int Property MostGiftDays = 7 AutoReadOnly Hidden

Int Property Debt = 0 Auto Hidden
{Wages the strongbox could not pay.}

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
		CollectGifts(Smallest(Days, MostGiftDays))
	EndIf
	If Days > 0 || Debt > 0
		Balance(DailyRents() * Days, DailyWages() * Days)
	EndIf
	Settling = False
EndFunction

; Rents pay the wages first, then the strongbox does.
Function Balance(Int aiRents, Int aiWages)
	MiscObject Gold = BSC_Purse.Gold()
	Int Due = Debt + aiWages - aiRents
	If Due < 0
		Strongbox.AddItem(Gold, -Due, True)
		Due = 0
	EndIf

	Int Paid = Smallest(Due, Strongbox.GetItemCount(Gold))
	If Paid > 0
		Strongbox.RemoveItem(Gold, Paid, True)
	EndIf
	Debt = Smallest(Due - Paid, DailyWages() * MostDaysOwed)
EndFunction

; Asked before any work. Says so when the staff is waiting for its wages.
Bool Function IsStaffPaid()
	Settle()
	If Debt > 0
		UnpaidMessage.Show(Debt)
		Return False
	EndIf
	Return True
EndFunction

Int Function DailyWages()
	Int Total = 0
	Int Index = Staff.Length
	While Index > 0
		Index -= 1
		If Staff[Index].IsOwned()
			Total += (Staff[Index] as BSC_Person).Wage
		EndIf
	EndWhile
	Return Total
EndFunction

Int Function DailyRents()
	Int Total = 0
	Int Index = Rooms.Length
	While Index > 0
		Index -= 1
		Total += Rooms[Index].Rent()
	EndWhile
	If Entertainer.IsOwned()
		Total += Total * EntertainerBonus / 100
	EndIf
	Return Total
EndFunction

Int Function CountStaff()
	Int Total = 0
	Int Index = Staff.Length
	While Index > 0
		Index -= 1
		Total += Staff[Index].IsOwned() as Int
	EndWhile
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

; Nobody left: what was owed goes with them.
Function StartOver()
	Int Index = Rooms.Length
	While Index > 0
		Index -= 1
		Rooms[Index].Clear()
	EndWhile
	Debt = 0
EndFunction

Int Function Smallest(Int aiOne, Int aiOther)
	If aiOne < aiOther
		Return aiOne
	EndIf
	Return aiOther
EndFunction
