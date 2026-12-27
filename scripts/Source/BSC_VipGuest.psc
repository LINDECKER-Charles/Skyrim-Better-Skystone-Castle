ScriptName BSC_VipGuest Extends ReferenceAlias
{Owner of a bed of the VIP Quarters.}

Event OnUnload()
	(GetOwningQuest() as BSC_VipQuarters).Arrive(GetID())
EndEvent

Event OnPackageStart(Package akNewPackage)
	(GetOwningQuest() as BSC_VipQuarters).Judge(GetID())
EndEvent

Event OnDeath(Actor akKiller)
	(GetOwningQuest() as BSC_VipQuarters).Release(GetID())
EndEvent
