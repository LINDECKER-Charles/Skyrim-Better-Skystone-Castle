ScriptName BSC_DecorSlot Extends ObjectReference
{A part of the Collection Hall that can be dressed in several styles. The player buys a style once, then switches at will.}

BSC_Decor[] Property Styles Auto
{The first one is free: it is what the hall starts with, and what it falls back to.}
GlobalVariable Property Chosen Auto
{Index of the style on display.}
Message Property Menu Auto
{One button per style, in the order of Styles, then one to leave.}

Function Open()
	Int Style = Menu.Show()
	If Style < Styles.Length && Styles[Style].Propose()
		Chosen.SetValueInt(Style)
		Apply()
	EndIf
EndFunction

; A style that was taken back cannot stay on display.
Function Apply()
	Int Current = Chosen.GetValueInt()
	If Current >= Styles.Length || !Styles[Current].IsOwned()
		Current = 0
		Chosen.SetValueInt(0)
	EndIf

	Int Index = Styles.Length
	While Index > 0
		Index -= 1
		Styles[Index].Place(Index == Current)
	EndWhile
EndFunction

; Reset is already a function of every reference.
Function StartOver()
	Chosen.SetValueInt(0)
EndFunction
