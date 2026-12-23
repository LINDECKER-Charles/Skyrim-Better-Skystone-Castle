ScriptName BSC_Theme Extends ObjectReference
{One of the three decoration themes. Data only: the controller BSC_DecorThemes decides every marker.}

Int Property Number Auto
{1 to 3: the value of BSC_DecorTheme while the castle follows it.}
String Property Title Auto
FormList Property Elements Auto
{Its BSC_ThemeElement references, in the order of the stands.}
ObjectReference Property Showroom Auto
{Enable parent of its ledgers, samples and dressing.}
Message Property ChosenMessage Auto

Int Function OwnedCount()
	Int Count = 0
	; At once: each GetAt would wait for a frame, and the lectern asks for the three themes before it opens.
	Form[] All = Elements.ToArray()
	Int Index = All.Length
	While Index > 0
		Index -= 1
		BSC_ThemeElement Element = All[Index] as BSC_ThemeElement
		If Element && Element.IsOwned()
			Count += 1
		EndIf
	EndWhile
	Return Count
EndFunction

; Writes the globals only: the caller applies.
Function SetAllOwned(Bool abOwned)
	Int Index = Elements.GetSize()
	While Index > 0
		Index -= 1
		BSC_ThemeElement Element = Elements.GetAt(Index) as BSC_ThemeElement
		If !Element
		ElseIf abOwned
			Element.SetOwned(True)
		Else
			Element.StartOver()
		EndIf
	EndWhile
EndFunction
