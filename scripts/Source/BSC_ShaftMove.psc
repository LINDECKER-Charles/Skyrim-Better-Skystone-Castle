ScriptName BSC_ShaftMove Extends BSC_LastVisit
{Moves the player into the Deep Armory that goes down around its shaft. What he puts his things in is where it was, or follows its marker: this only carries what lies
about, on floors that are gone or under a wall of today, to one place by the entrance. It works once, the first time that the room is there with this version. Whatever stops it, each thing is
where it was or by the entrance, and the next visit goes on. Chest is a mere marker: nothing goes into anything. It stands where whoever comes in arrives.}

FormList Property Racks Auto
{The racks of the armourer's room: what hangs there stays.}

; None of these relies on an initial value.
Form[] Hung ; read once per visit
Float PlaceX
Float PlaceY
Float PlaceZ
Int Told ; how many of the things laid down he heard of

BSC_ShaftMove Function Get() Global
	Return Game.GetFormFromFile(0x0F03B1, BSC_Hall.PluginName()) as BSC_ShaftMove
EndFunction

; For whoever hears that a game was loaded: a save made inside may stand in a wall, or over the shaft.
Function Loaded()
	If !Done && IsHere()
		Game.GetPlayer().MoveTo(Self)
		RegisterForSingleUpdate(1.0)
	EndIf
EndFunction

Function Carry(Cell akRoom, Int aiVisit)
	WaitForTheFormerMove(aiVisit)
	ReadRacks()
	PlaceX = Chest.GetPositionX()
	PlaceY = Chest.GetPositionY()
	PlaceZ = Chest.GetPositionZ()
	Parent.Carry(akRoom, aiVisit)
EndFunction

; A save older than 0.2.0 meets both rooms at once: the first move puts what lies about into a chest, and two scripts never take the same thing. One that died with
; its saved game never says that it is over.
Function WaitForTheFormerMove(Int aiVisit)
	BSC_ArmoryMove Former = BSC_ArmoryMove.Get()
	Int Tries = 60
	While Former && Tries > 0 && Continues(aiVisit) && Former.IsWorking()
		Tries -= 1
		Utility.Wait(0.5)
	EndWhile
EndFunction

Function ReadRacks()
	Form[] Found = new Form[64]
	Int Index = Racks.GetSize()
	While Index > 0
		Index -= 1
		WeaponRackActivateSCRIPT Rack = Racks.GetAt(Index) as WeaponRackActivateSCRIPT
		If Rack
			Found[Index] = Rack.PlayersDroppedWeapon
		EndIf
	EndWhile
	Hung = Found
EndFunction

; What hangs on a rack, and what was laid down here already, stays.
Bool Function IsInside(ObjectReference akPiece)
	If Hung.Find(akPiece) >= 0
		Return False
	EndIf
	Float East = akPiece.GetPositionX() - PlaceX
	Float North = akPiece.GetPositionY() - PlaceY
	Float Up = akPiece.GetPositionZ() - PlaceZ
	Return East < 0.0 || East > 300.0 || North < 50.0 || North > 350.0 || Up < -50.0 || Up > 400.0
EndFunction

; To the entrance of this room, which stays open.
Function SendPeople(Cell akRoom, Int aiVisit)
	Int Index = akRoom.GetNumRefs(43)
	While Index > 0 && Continues(aiVisit)
		Index -= 1
		ObjectReference Who = akRoom.GetNthRef(Index, 43)
		If Who && Who != Game.GetPlayer() && !(Who as MannequinActivatorSCRIPT)
			Who.MoveTo(Self)
		EndIf
	EndWhile
EndFunction

; Nobody who left nothing there hears of it.
Function Tell()
	If Laid > Told
		Told = Laid
		Debug.Notification("What lay about in the Deep Armory is by the rail, to the right of the register.")
	EndIf
EndFunction

Function TellWithoutSkse()
	Debug.Notification("Without SKSE64, what lay about in the former Deep Armory stays where it was.")
EndFunction
