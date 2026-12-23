ScriptName BSC_ThemeElement Extends BSC_Purchase
{One element of a decoration theme. It shows while its theme is the castle's and the player owns it, or tries it. It holds data only: the
controller BSC_DecorThemes decides every marker.}

Int Property Theme Auto
{Number of its theme.}
ObjectReference Property Marker Auto
{Enable parent of its own pieces. Not Shown: the tools read Shown as "shown once bought", whatever the theme.}
FormList Property Carries Auto
{Layers of Lazz's decoration that it shows. Always there, maybe empty.}
FormList Property Replaces Auto
{Fixtures it hides. Always there, maybe empty.}
FormList Property Needs Auto
{Empty, or the one section that holds everything it brings in.}

; Name of its offer, empty until it was read once.
String Name

; A save keeps the title it first met, and an element may change its name: its offer is a record, always read from the plugin.
String Function GetTitle()
	If !Name
		ReadName()
	EndIf
	Return Name
EndFunction

; Asked after each load too: the game answers once per frame, and a page of the menu has thirty of them.
Function ReadName()
	String Current = Offer.GetName()
	If !Current
		Current = Title
	EndIf
	Name = Current
EndFunction

; Offer buttons: 0 buys, 1 tries, 2 leaves. True when the player owns it in the end.
Bool Function Propose()
	If IsOwned()
		Return True
	EndIf
	BSC_Purchase Missing = FirstMissing()
	If Missing
		Debug.MessageBox("First build the " + Missing.GetTitle() + ".")
		Return False
	EndIf
	Int Choice = Offer.Show(GetPrice())
	If Choice == 1
		BSC_DecorThemes Themes = BSC_DecorThemes.Get()
		If Themes
			Themes.Try(Self)
		EndIf
		Return False
	EndIf
	Return Choice == 0 && Buy()
EndFunction

BSC_Purchase Function FirstMissing()
	If !Needs
		Return None
	EndIf
	Int Index = Needs.GetSize()
	While Index > 0
		Index -= 1
		BSC_Purchase Section = Needs.GetAt(Index) as BSC_Purchase
		If Section && !Section.IsOwned()
			Return Section
		EndIf
	EndWhile
	Return None
EndFunction

; Buy() writes the global, then calls this. Never Place: the controller alone decides the marker.
Function Apply()
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If Themes
		Themes.Bought(Self)
	EndIf
EndFunction
