ScriptName BSC_TableService Extends Quest
{Service at the tables of the Dining Hall: the waitresses walk between the tables, and one of them comes over when the player sits down.
A quest of its own, looked up by FormID: the household of a save made before it existed keeps the list of people it had then.}

BSC_Purchase[] Property Staff Auto
{The waitresses, all of the type BSC_Person.}
GlobalVariable Property Called Auto
{1 while the player sits at the tables and has not been served: the waitress walks over.}
ObjectReference Property Tables Auto
{Middle of the tables.}
Float Property Reach = 1000.0 Auto
{How far from it a seat is at the tables.}

; BSC_TableServiceQuest
BSC_TableService Function Get() Global
	Return Game.GetFormFromFile(0x0F0000, BSC_Hall.PluginName()) as BSC_TableService
EndFunction

; Asked by the player alias.
Function SitDown(ObjectReference akSeat)
	If akSeat && akSeat.GetParentCell() == Tables.GetParentCell() && akSeat.GetDistance(Tables) <= Reach
		Call(True)
	EndIf
EndFunction

; Sent away once the player has been served, or has got up.
Function Call(Bool abCalled)
	If Called.GetValueInt() == abCalled as Int
		Return
	EndIf
	Called.SetValueInt(abCalled as Int)
	Int Index = Staff.Length
	While Index > 0
		Index -= 1
		If Staff[Index].IsOwned()
			(Staff[Index] as BSC_Person).Who.EvaluatePackage()
		EndIf
	EndWhile
EndFunction

Int Function CountHiredBeyond(BSC_Purchase[] akListed)
	Int Total = 0
	Int Index = Staff.Length
	While Index > 0
		Index -= 1
		If akListed.Find(Staff[Index]) < 0 && Staff[Index].IsOwned()
			Total += 1
		EndIf
	EndWhile
	Return Total
EndFunction
