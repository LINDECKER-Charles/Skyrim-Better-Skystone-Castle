ScriptName BSC_ArmoryMove Extends ObjectReference
{Moves the player into the Deep Armory rebuilt on two storeys. What the earlier room held in the racks, shelves, cases and mannequins that are gone, or lying
on its floors, goes into one chest by the door. Runs once, the first time the room is there with this version; in a new game it finds nothing.
It stands where the player arrives.}

FormList Property Retired Auto
{Everything of the earlier room that could hold something and has no place in this one: out of sight, still in the plugin.}

FormList Property Kept Auto
{A persistent piece that stays but changed place, then the marker of its new place, and so on.}

ObjectReference Property Chest Auto
{Shown once it holds something.}

Bool Done
Bool Busy

BSC_ArmoryMove Function Get() Global
	Return Game.GetFormFromFile(0x0F0028, BSC_Hall.PluginName()) as BSC_ArmoryMove
EndFunction

Event OnCellAttach()
	Move()
EndEvent

; For whoever hears that a game was loaded: a save made inside stands on floors that are gone.
Function Loaded()
	If !Done && Game.GetPlayer().GetParentCell() == GetParentCell()
		Game.GetPlayer().MoveTo(Self)
		Move()
	EndIf
EndFunction

; For BSC_ShaftMove. It stays true for good in a save made while the move was at work.
Bool Function IsWorking()
	Return Busy && !Done
EndFunction

Function Move()
	If Done || Busy
		Return
	EndIf
	Busy = True
	; The scripts of the game hang the weapons and dress the mannequins again on each arrival: they go first.
	Utility.Wait(2.0)
	Settle()
	Empty()
	If GetParentCell().IsAttached()
		Gather(GetParentCell())
		; The player may have left meanwhile, and the room no longer counts what it holds: the next arrival takes the rest.
		Done = GetParentCell().IsAttached()
	EndIf
	Busy = False
	If Chest.GetNumItems() > 0
		Chest.Enable()
		Debug.Notification("What the former Deep Armory held on its racks and in its corners is in the chest by the door.")
	EndIf
EndFunction

; A save keeps some pieces where it first met them.
Function Settle()
	Int Index = Kept.GetSize()
	While Index > 1
		Index -= 2
		ObjectReference Piece = Kept.GetAt(Index) as ObjectReference
		ObjectReference Spot = Kept.GetAt(Index + 1) as ObjectReference
		If Piece.GetDistance(Spot) > 1.0 || Math.Abs(Piece.GetAngleZ() - Spot.GetAngleZ()) > 1.0
			Piece.MoveTo(Spot)
		EndIf
		; Its weapon goes to the chest with the rest: the rack is free again.
		WeaponRackActivateSCRIPT Rack = Piece as WeaponRackActivateSCRIPT
		If Rack
			Rack.PlayersDroppedWeapon = None
			Rack.Enable()
		EndIf
		; An earlier version made the empty ones invisible under its show pieces.
		Actor Body = Piece as Actor
		If Body
			Body.SetAlpha(1.0)
		EndIf
	EndWhile
EndFunction

Function Empty()
	Int Index = Retired.GetSize()
	While Index > 0
		Index -= 1
		ObjectReference Piece = Retired.GetAt(Index) as ObjectReference
		If Piece.GetNumItems() > 0
			Piece.RemoveAllItems(Chest, True, True)
		EndIf
		MannequinActivatorSCRIPT Body = Piece as MannequinActivatorSCRIPT
		If Body
			Undress(Body)
		EndIf
		Piece.Disable()
	EndWhile
EndFunction

; What it remembers would be made anew the next time it dresses.
Function Undress(MannequinActivatorSCRIPT akBody)
	akBody.ArmorSlot01 = None
	akBody.ArmorSlot02 = None
	akBody.ArmorSlot03 = None
	akBody.ArmorSlot04 = None
	akBody.ArmorSlot05 = None
	akBody.ArmorSlot06 = None
	akBody.ArmorSlot07 = None
	akBody.ArmorSlot08 = None
	akBody.ArmorSlot09 = None
	akBody.ArmorSlot10 = None
EndFunction

; What hung on a rack, lay in a glass case or on the floor. Followers left in the room come to the door as well.
Function Gather(Cell akRoom)
	Collect(akRoom, 41) ; weapons
	Collect(akRoom, 26) ; armor and jewels
	Collect(akRoom, 42) ; ammunition
	Collect(akRoom, 32) ; miscellaneous
	Collect(akRoom, 27) ; books
	Collect(akRoom, 46) ; potions and food
	Collect(akRoom, 30) ; ingredients
	Collect(akRoom, 52) ; soul gems
	Collect(akRoom, 45) ; keys
	Collect(akRoom, 23) ; scrolls
	Collect(akRoom, 31) ; torches
	Int Index = akRoom.GetNumRefs(43)
	While Index > 0
		Index -= 1
		Actor Who = akRoom.GetNthRef(Index, 43) as Actor
		If Who && Who.IsPlayerTeammate()
			Who.MoveTo(Self)
		EndIf
	EndWhile
EndFunction

Function Collect(Cell akRoom, Int aiType)
	Int Index = akRoom.GetNumRefs(aiType)
	While Index > 0
		Index -= 1
		ObjectReference Piece = akRoom.GetNthRef(Index, aiType)
		If Piece && !Piece.IsDisabled() && !IsOurs(Piece)
			Chest.AddItem(Piece, 1, True)
		EndIf
	EndWhile
EndFunction

; Placed by this plugin: scenery. The first two digits of the number say which plugin it comes from.
Bool Function IsOurs(ObjectReference akPiece)
	Return akPiece.GetFormID() / 0x1000000 == GetFormID() / 0x1000000
EndFunction
