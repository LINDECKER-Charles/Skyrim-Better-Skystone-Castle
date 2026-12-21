ScriptName BSC_DecorKind Extends BSC_Purchase
{One kind of decoration for the whole castle, such as its carpets. The castle goes without until it is paid for. The player then
chooses its style, or puts it away. Shown is the enable parent of the pieces that look the same in every style.}

ObjectReference[] Property Styles Auto
{Enable parent of the pieces of each style. The first one is how the castle was built.}
Bool Property BuiltIn = False Auto
{True for what the rooms cannot do without: it is there from the start, and only its other styles are for sale.}
Message Property Menu Auto
{One button per style, in the order of Styles, then one to do without unless it is built in, then one to leave.}

Int Property Chosen = 0 Auto Hidden
{Index of the style that the castle shows. After the last one, it does without.}

; False when the player leaves everything as it is.
Bool Function Choose()
	Int Choice = Menu.Show()
	If Choice < 0 || Choice > Styles.Length || (BuiltIn && Choice == Styles.Length)
		Return False
	EndIf

	Chosen = Choice
	Apply()
	Return True
EndFunction

Function Apply()
	Int Style = Chosen
	If !IsOwned()
		Style = 0
		If !BuiltIn
			Style = Styles.Length
		EndIf
	EndIf

	Place(Style < Styles.Length)
	Int Index = Styles.Length
	While Index > 0
		Index -= 1
		If Index != Style
			Styles[Index].DisableNoWait()
		EndIf
	EndWhile
	If Style < Styles.Length
		Styles[Style].EnableNoWait()
	EndIf
EndFunction

Function StartOver()
	Parent.StartOver()
	Chosen = 0
EndFunction
