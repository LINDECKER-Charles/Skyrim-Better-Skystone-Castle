ScriptName BSC_RegisterStand Extends ObjectReference
{Lectern of a register that serves a whole room. It is easier to point at than the book that lies on it: both open the same menu.}

ObjectReference Property Register Auto

Event OnActivate(ObjectReference akActionRef)
	Register.Activate(akActionRef)
EndEvent
