ScriptName BSC_ThemeSelector Extends BSC_Usable
{Lectern of the showroom: the castle follows the theme chosen here. Free, at any time.}

Message Property Menu Auto
{Receives the number of elements owned in each theme. Buttons: the three titles, then Leave.}

Function Use()
	BSC_DecorThemes Themes = BSC_DecorThemes.Get()
	If !Themes
		Return
	EndIf
	Int Choice = Menu.Show(Themes.OwnedCount(1), Themes.OwnedCount(2), Themes.OwnedCount(3))
	If Choice >= 0 && Choice < 3
		Themes.Choose(Choice + 1)
		BSC_Showroom.Changed()
	EndIf
EndFunction
