ScriptName BSC_WorksLoader Extends ReferenceAlias
{Applies the progress of the castle to a loaded game, so that what a new version of the mod adds is closed or open as it should.}

Event OnPlayerLoadGame()
	; First, and whatever becomes of the rest: he leaves a room that was rebuilt around him, all of them in release 5 of the markers, and the castle's own walls stand again in a save that a theme
	; had hidden them in.
	Bool Behind = False
	BSC_ThemeShells Shells = BSC_ThemeShells.Get()
	If Shells
		BSC_DecorThemes Themes = BSC_DecorThemes.Get()
		If Themes && Themes.IsOlderThan(5)
			Behind = True
			; The former arcanaeum first: the way out of the hall it was in leads elsewhere.
			If !BSC_Hall.LeaveFormerArcanaeum()
				Shells.LeaveRebuiltRooms()
			EndIf
		EndIf
		Shells.Stand()
	EndIf
	; Once the walls stand: this takes its time.
	If Behind
		BSC_ArcanaeumMove.Fetch()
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
	BSC_Library Library = BSC_Library.Get()
	If Library
		Library.Loaded()
	EndIf
	BSC_ArmoryMove Armory = BSC_ArmoryMove.Get()
	If Armory
		Armory.Loaded()
	EndIf
	BSC_ShaftMove Shaft = BSC_ShaftMove.Get()
	If Shaft
		Shaft.Loaded()
	EndIf
	BSC_WingMove Wing = BSC_WingMove.Get()
	If Wing
		Wing.Loaded()
	EndIf
	BSC_HallMove Display = BSC_HallMove.Get()
	If Display
		Display.Loaded()
	EndIf
	BSC_HallRooms HallRooms = BSC_HallRooms.Get()
	If HallRooms
		HallRooms.Loaded()
	EndIf
	(GetOwningQuest() as BSC_Works).Loaded()
	BSC_Showroom.Loaded()
EndEvent
