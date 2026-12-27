ScriptName BSC_AccountBook Extends BSC_Usable
{Accounts of the castle, on the desk of the Company Hall, and the people hired: their pages are no longer on the boards. The linked marker is where the ones who
are called arrive.}

BSC_Household Property Household Auto
Message Property Summary Auto
{Receives, in order: people hired, guests, rents and sales per day, then the rents, tips and sales since the last reading, and the gold in the strongbox.
The first button leads to the people hired.}

Event OnCellAttach()
	Household.StrikeTheDead()
EndEvent

Function Use()
	Household.Settle()
	Int Gold = Household.Strongbox.GetItemCount(BSC_Purse.Gold())
	Int Choice = Summary.Show(Household.CountStaff(), Household.CountGuests(), Household.DailyRents(), Household.DailySales(), Household.Rented, Household.Tipped, Household.Sold, Gold)
	Household.CloseAccounts()
	If Choice == 0
		OpenContracts()
	EndIf
EndFunction

; ---- The people hired. Everything is looked up by FormID: a save made before leaves a new property empty.

Function OpenContracts()
	Int Trade = (Game.GetFormFromFile(0x0F0483, BSC_Hall.PluginName()) as Message).Show()
	FormList People = PeopleOf(Trade)
	If !People
		Return
	EndIf
	; For each of them, their purchase and what they are hired for. The buttons keep their numbers when some are hidden.
	Int Place = QuestionAbout(Trade).Show() * 2
	If Place < 0 || Place >= People.GetSize()
		Return
	EndIf
	Manage(People.GetAt(Place) as BSC_Person, People.GetAt(Place + 1) as Message)
EndFunction

; Buttons of the menu, in order: send for them, end the contract, leave.
Function Manage(BSC_Person akPerson, Message akMenu)
	Int Choice = akMenu.Show()
	If Choice != 0 && Choice != 1
		Return
	EndIf
	If !akPerson.IsAround()
		(Game.GetFormFromFile(0x0F0484, BSC_Hall.PluginName()) as Message).Show()
	ElseIf Choice == 0
		akPerson.Summon(GetLinkedRef())
	Else
		akPerson.Dismiss()
	EndIf
EndFunction

; None for the last button, that leaves.
FormList Function PeopleOf(Int aiTrade)
	If aiTrade == 0
		Return Game.GetFormFromFile(0x0F0485, BSC_Hall.PluginName()) as FormList
	ElseIf aiTrade == 1
		Return Game.GetFormFromFile(0x0F0486, BSC_Hall.PluginName()) as FormList
	ElseIf aiTrade == 2
		Return Game.GetFormFromFile(0x0F0487, BSC_Hall.PluginName()) as FormList
	ElseIf aiTrade == 3
		Return Game.GetFormFromFile(0x0F0488, BSC_Hall.PluginName()) as FormList
	EndIf
	Return None
EndFunction

Message Function QuestionAbout(Int aiTrade)
	If aiTrade == 0
		Return Game.GetFormFromFile(0x0F0489, BSC_Hall.PluginName()) as Message
	ElseIf aiTrade == 1
		Return Game.GetFormFromFile(0x0F048A, BSC_Hall.PluginName()) as Message
	ElseIf aiTrade == 2
		Return Game.GetFormFromFile(0x0F048B, BSC_Hall.PluginName()) as Message
	EndIf
	Return Game.GetFormFromFile(0x0F048C, BSC_Hall.PluginName()) as Message
EndFunction
