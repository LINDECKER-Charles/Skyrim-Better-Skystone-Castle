ScriptName BSC_RegisterStand Extends ObjectReference
{Furniture that opens something else. The lectern of a register is easier to point at than the book that lies on it: both open the same menu.
The bookcases of the Crafting Wing all open the one container among them.}

ObjectReference Property Register Auto

Event OnActivate(ObjectReference akActionRef)
	Register.Activate(akActionRef)
EndEvent
