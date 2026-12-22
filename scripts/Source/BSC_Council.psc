ScriptName BSC_Council Extends BSC_Usable
{Flag on the map of the war room: calls the hired adventurers to sit around the table for a few hours. Their packages wait for the global.}

BSC_Adventurer[] Property Company Auto
{The same as the one of the war table.}
GlobalVariable Property Called Auto
{1 while they are called: a package of theirs, before all the others, sits them around the table.}
ObjectReference Property Arrival Auto
{On the floor of the war room, where the ones who are elsewhere arrive. The others walk.}
Float Property CouncilHours = 4.0 Auto
Message Property NobodyMessage Auto
Message Property CalledMessage Auto
{Receives the number of adventurers called, and the hours.}
Message Property Menu Auto
{While they sit. Receives the hours left. The first button sends them back.}

; Side by side around the point of arrival, not on top of each other.
Float Property ArrivalSpacing = 60.0 AutoReadOnly

; In days, like the clock of the game.
Float EndsAt = 0.0

; The game may have missed the hour while the player was away.
Function Use()
	MoveOn()
	If Called.GetValueInt() == 1
		If Menu.Show(Math.Ceiling(HoursLeft())) == 0
			Dismiss()
		EndIf
	ElseIf !Gather()
		NobodyMessage.Show()
	EndIf
EndFunction

; False when nobody can come: away on an expedition, travelling with the player or not hired.
Bool Function Gather()
	Int Count = 0
	Int Index = Company.Length
	While Index > 0
		Index -= 1
		Count += Company[Index].IsAvailable() as Int
	EndWhile
	If Count == 0
		Return False
	EndIf

	; Set before anyone moves: their package waits for it.
	Called.SetValueInt(1)
	EndsAt = Utility.GetCurrentGameTime() + CouncilHours / 24.0
	RegisterForSingleUpdateGameTime(CouncilHours)

	Cell Room = Arrival.GetParentCell()
	Int Spot = 0
	Index = Company.Length
	While Index > 0
		Index -= 1
		If Company[Index].IsAvailable()
			Actor Member = Company[Index].Who
			If Member.GetParentCell() != Room
				Member.MoveTo(Arrival, ArrivalSpacing * Math.Cos(Spot * 45.0), ArrivalSpacing * Math.Sin(Spot * 45.0))
				Spot += 1
			EndIf
			Member.EvaluatePackage()
		EndIf
	EndWhile
	CalledMessage.Show(Count, CouncilHours)
	Return True
EndFunction

; Back to their day.
Function Dismiss()
	Called.SetValueInt(0)
	UnregisterForUpdateGameTime()
	Int Index = Company.Length
	While Index > 0
		Index -= 1
		Company[Index].Who.EvaluatePackage()
	EndWhile
EndFunction

Float Function HoursLeft()
	Return (EndsAt - Utility.GetCurrentGameTime()) * 24.0
EndFunction

; An update may come a few minutes early: it waits for the rest.
Event OnUpdateGameTime()
	MoveOn()
	If Called.GetValueInt() == 1
		RegisterForSingleUpdateGameTime(HoursLeft())
	EndIf
EndEvent

Function MoveOn()
	If Called.GetValueInt() == 1 && HoursLeft() < 0.1
		Dismiss()
	EndIf
EndFunction
