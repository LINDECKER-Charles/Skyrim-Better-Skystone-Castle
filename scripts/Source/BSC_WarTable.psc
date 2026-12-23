ScriptName BSC_WarTable Extends BSC_Service
{Book of the war room: sends the hired adventurers on an expedition. They are gone for a while, and what they find waits in a chest.}

BSC_Adventurer[] Property Company Auto
BSC_Person[] Property Guards Auto
{Each one hired makes the expeditions safer.}
Message Property Menu Auto
{One button per destination, then one to leave.}
Int[] Property Needed Auto
{Adventurers each destination takes at least.}
Int[] Property Days Auto
Int[] Property Danger Auto
{Percentage taken off the chances of success.}
LeveledItem[] Property Loot Auto
{What an expedition brings back, twice when it goes well.}
ObjectReference Property LootChest Auto
Message Property TooFewMessage Auto
{Receives the number needed and the number available.}
Message Property ConfirmMessage Auto
{Receives the number of adventurers, the days and the chances of success. The first button sends them.}
Message Property AwayMessage Auto
{Receives the hours left.}
Message Property SuccessMessage Auto
Message Property FailureMessage Auto

; Destination of the expedition under way, below 0 when there is none.
Int Destination = -1
Float BackAt = 0.0

; None in a plugin that does not have it, or while its script is not there yet.
BSC_WarTable Function Get() Global
	Return Game.GetFormFromFile(0x020EDE, BSC_Hall.PluginName()) as BSC_WarTable
EndFunction

; The two below only look: nobody comes back because of them.
; Rank of the destination in the menu, from 0. Below 0 when nobody is away.
Int Function GetDestination()
	Return Destination
EndFunction

; 0 once the hour has come: the message of the return is on its way.
Int Function HoursLeft()
	Float DaysLeft = BackAt - Utility.GetCurrentGameTime()
	If DaysLeft <= 0.0
		Return 0
	EndIf
	Return Math.Ceiling(DaysLeft * 24.0)
EndFunction

Function Use()
	If Destination >= 0
		Float DaysLeft = BackAt - Utility.GetCurrentGameTime()
		If DaysLeft > 0.0
			AwayMessage.Show(Math.Ceiling(DaysLeft * 24.0))
			Return
		EndIf
		; The game may have missed the hour while the player was away.
		ComeBack()
	EndIf
	Parent.Use()
EndFunction

Bool Function Serve()
	Int Choice = Menu.Show()
	If Choice < 0 || Choice >= Needed.Length
		Return False
	EndIf

	Int Ready = CountAvailable()
	If Ready < Needed[Choice]
		TooFewMessage.Show(Needed[Choice], Ready)
		Return False
	EndIf
	If ConfirmMessage.Show(Ready, Days[Choice], Chances(Choice, Ready)) != 0
		Return False
	EndIf
	Depart(Choice)
	Return True
EndFunction

Function Depart(Int aiDestination)
	Int Index = Company.Length
	While Index > 0
		Index -= 1
		If Company[Index].IsAvailable()
			Company[Index].SetAway(True)
		EndIf
	EndWhile
	Destination = aiDestination
	BackAt = Utility.GetCurrentGameTime() + Days[aiDestination]
	RegisterForSingleUpdateGameTime(Days[aiDestination] * 24.0)
EndFunction

Int Function CountAvailable()
	Int Total = 0
	Int Index = Company.Length
	While Index > 0
		Index -= 1
		Total += Company[Index].IsAvailable() as Int
	EndWhile
	Return Total
EndFunction

Int Function CountGuards()
	Int Total = 0
	Int Index = Guards.Length
	While Index > 0
		Index -= 1
		Total += Guards[Index].IsOwned() as Int
	EndWhile
	Return Total
EndFunction

; Between 10 and 95 percent.
Int Function Chances(Int aiDestination, Int aiAdventurers)
	Int Result = 60 + aiAdventurers * 10 + CountGuards() * 2 - Danger[aiDestination]
	If Result > 95
		Return 95
	ElseIf Result < 10
		Return 10
	EndIf
	Return Result
EndFunction

Event OnUpdateGameTime()
	If Destination >= 0
		ComeBack()
	EndIf
EndEvent

; A failed expedition comes back with half of what it could have found, and never fewer people.
Function ComeBack()
	; Claimed first: the hour and the player may both bring them back.
	Int From = Destination
	Destination = -1
	If From < 0
		Return
	EndIf

	Int Returned = 0
	Int Index = Company.Length
	While Index > 0
		Index -= 1
		If Company[Index].IsAway
			Company[Index].SetAway(False)
			Returned += 1
		EndIf
	EndWhile
	; The castle was started over while they were away.
	If Returned == 0
		Return
	EndIf

	Int Finds = 1
	Bool Success = Utility.RandomInt(1, 100) <= Chances(From, Returned)
	If Success
		Finds = 2
	EndIf
	LootChest.AddItem(Loot[From], Finds, True)
	If Success
		SuccessMessage.Show()
	Else
		FailureMessage.Show()
	EndIf
EndFunction
