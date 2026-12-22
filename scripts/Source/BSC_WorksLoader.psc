ScriptName BSC_WorksLoader Extends ReferenceAlias
{Applies the progress of the castle to a loaded game, so that what a new version of the mod adds is closed or open as it should.}

Event OnPlayerLoadGame()
	; First, and whatever becomes of the rest: the castle's own walls stand again in a save that a theme had hidden them in.
	BSC_ThemeShells Shells = BSC_ThemeShells.Get()
	If Shells
		Shells.Stand()
	EndIf
	; A save made behind a black screen gets its picture back.
	BSC_Progress Sign = BSC_Progress.Get()
	If Sign
		Sign.Loaded()
	EndIf
	BSC_ArmoryDemo Demo = BSC_ArmoryDemo.Get()
	If Demo
		Demo.Loaded()
	EndIf
	(GetOwningQuest() as BSC_Works).Loaded()
EndEvent
