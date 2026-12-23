ScriptName BSC_WorksLoader Extends ReferenceAlias
{Applies the progress of the castle to a loaded game, so that what a new version of the mod adds is closed or open as it should.}

Event OnPlayerLoadGame()
	; First, and whatever becomes of the rest: he leaves a room that was rebuilt around him, and the castle's own walls stand again in a save that a theme
	; had hidden them in.
	BSC_ThemeShells Shells = BSC_ThemeShells.Get()
	If Shells
		BSC_DecorThemes Themes = BSC_DecorThemes.Get()
		If Themes && Themes.IsBehind()
			Shells.LeaveRebuiltRooms()
		EndIf
		If Themes && Themes.IsOlderThan(5)
			BSC_HallMove.Reopen()
		EndIf
		Shells.Stand()
	EndIf
	; A save made behind a black screen gets its picture back.
	BSC_Progress Sign = BSC_Progress.Get()
	If Sign
		Sign.Loaded()
	EndIf
	BSC_Uniques Uniques = BSC_Uniques.Get()
	If Uniques
		Uniques.Loaded()
	EndIf
	BSC_ArmoryMove Armory = BSC_ArmoryMove.Get()
	If Armory
		Armory.Loaded()
	EndIf
	BSC_HallMove Display = BSC_HallMove.Get()
	If Display
		Display.Loaded()
	EndIf
	(GetOwningQuest() as BSC_Works).Loaded()
	BSC_Showroom.Loaded()
EndEvent
