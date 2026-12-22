ScriptName BSC_WorksLoader Extends ReferenceAlias
{Applies the progress of the castle to a loaded game, so that what a new version of the mod adds is closed or open as it should.}

Event OnPlayerLoadGame()
	; First, and whatever becomes of the rest: a save made behind a black screen gets its picture back.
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
	(GetOwningQuest() as BSC_Works).Loaded()
EndEvent
