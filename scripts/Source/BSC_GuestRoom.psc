ScriptName BSC_GuestRoom Extends BSC_Usable
{Key of a guest room, over the desk of the Company Hall: one bed, one guest at a time, chosen among the people who asked for it.}

BSC_Purchase Property Quarters Auto
{Section the room belongs to.}
Message Property NoQuartersMessage Auto
Actor[] Property Guests Auto
Int[] Property Rents Auto
{Gold each guest pays per day.}
Int[] Property Spendings Auto
{Gold each guest spends on food and drink per day, when someone sells them.}
Int[] Property Tips Auto
{Most gold each guest leaves on top of that per day. Some leave nothing, whatever the day.}
LeveledItem[] Property Gifts Auto
{What each guest leaves for their host every day.}
Int[] Property GiftCounts Auto
Message Property Menu Auto
{One button per guest, then one to leave the room empty, then one to leave the board.}
Message Property WelcomeMessage Auto
{Receives the rent.}
ObjectReference Property HangingKey Auto
{Gone from the board while someone lives in the room.}
GlobalVariable Property Occupant Auto
{0 when the room is empty, otherwise the rank of the guest, from 1.}
Message[] Property LivingMessages Auto
{One per guest: tells that they live here. The first button goes on to the menu.}
Int Property MostTipDays = 7 AutoReadOnly Hidden

Function Use()
	If !Quarters.IsOwned()
		NoQuartersMessage.Show()
		Return
	EndIf

	Int Living = Current()
	If Living >= 0 && LivingMessages[Living].Show() != 0
		Return
	EndIf
	Int Choice = Menu.Show()
	If Choice < 0 || Choice > Guests.Length
		Return
	EndIf

	BSC_Works.Get().Household.Settle()
	If Choice == Guests.Length
		Occupant.SetValueInt(0)
	Else
		Occupant.SetValueInt(Choice + 1)
		WelcomeMessage.Show(Rents[Choice])
	EndIf
	Apply()
EndFunction

; Index of the guest in the lists, below 0 when nobody lives there.
Int Function Current()
	If !Quarters.IsOwned()
		Return -1
	EndIf
	Return Occupant.GetValueInt() - 1
EndFunction

Function Apply()
	Int Living = Current()
	If Living < 0
		HangingKey.EnableNoWait()
	Else
		HangingKey.DisableNoWait()
	EndIf

	Int Index = Guests.Length
	While Index > 0
		Index -= 1
		If Index != Living
			Guests[Index].DisableNoWait()
		ElseIf Guests[Index].IsDisabled()
			Guests[Index].MoveToMyEditorLocation()
			Guests[Index].EnableNoWait()
		EndIf
	EndWhile
EndFunction

Int Function Rent()
	Return AmountOf(Rents)
EndFunction

Int Function Spending()
	Return AmountOf(Spendings)
EndFunction

; Each day has its own luck. A long absence goes on at the pace of its first days: it must not take a draw per day.
Int Function Tip(Int aiDays)
	Int Most = AmountOf(Tips)
	If Most == 0
		Return 0
	EndIf
	Int Drawn = aiDays
	If Drawn > MostTipDays
		Drawn = MostTipDays
	EndIf

	Int Total = 0
	Int Left = Drawn
	While Left > 0
		Left -= 1
		Total += Utility.RandomInt(0, Most)
	EndWhile
	Return Total * aiDays / Drawn
EndFunction

; Of whoever lives there, 0 when nobody does.
Int Function AmountOf(Int[] aiAmounts)
	Int Living = Current()
	If Living < 0
		Return 0
	EndIf
	Return aiAmounts[Living]
EndFunction

Function LeaveGifts(ObjectReference akChest, Int aiDays)
	Int Living = Current()
	If Living >= 0
		akChest.AddItem(Gifts[Living], GiftCounts[Living] * aiDays, True)
	EndIf
EndFunction

Function Reconsider()
	Int Living = Current()
	If Living >= 0
		Guests[Living].EvaluatePackage()
	EndIf
EndFunction

Function Clear()
	Occupant.SetValueInt(0)
EndFunction
