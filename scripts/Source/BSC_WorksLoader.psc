ScriptName BSC_WorksLoader Extends ReferenceAlias
{Applies the progress of the castle to a loaded game, so that what a new version of the mod adds is closed or open as it should.}

Event OnPlayerLoadGame()
	(GetOwningQuest() as BSC_Works).ApplySoon(1.0)
EndEvent
