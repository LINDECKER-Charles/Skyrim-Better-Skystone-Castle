ScriptName BSC_Diner Extends ReferenceAlias
{The player: sitting down at the tables of the Dining Hall calls a waitress over.}

Event OnSit(ObjectReference akFurniture)
	(GetOwningQuest() as BSC_TableService).SitDown(akFurniture)
EndEvent

Event OnGetUp(ObjectReference akFurniture)
	(GetOwningQuest() as BSC_TableService).Call(False)
EndEvent
