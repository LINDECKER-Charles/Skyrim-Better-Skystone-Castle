ScriptName BSC_Bather Extends Quest
{Undresses the player in the bath, and dresses them again with the same pieces. On a quest, which asks where the player is as long as they are
undressed: the water is unloaded when they leave by a door, a spell or the map, and never tells.}

Cell Property BathCell Auto
{Where the bath is.}
Float Property Surface Auto
{Feet under this height are in the water: nothing else of the cell is as low.}
Float Property Brim Auto
{Feet over this height have left it. Higher than the surface, so that a jump in the water is not a way out.}

; What was taken off, one entry per slot of GetSlots, and which one of its kind it is: a tempered cuirass is not any cuirass.
Form[] Worn
Int[] WornIds

; BSC_BatherQuest
BSC_Bather Function Get() Global
	Return Game.GetFormFromFile(0x0F0004, BSC_Hall.PluginName()) as BSC_Bather
EndFunction

; BSC_BathUndress: 1 when the player wants to undress in the bath.
GlobalVariable Function GetSwitch() Global
	Return Game.GetFormFromFile(0x0F000A, BSC_Hall.PluginName()) as GlobalVariable
EndFunction

; BSC_PoolSurface, in the bath of the Company Hall, as high as the box of its water: a save made before it existed could not tell where it is.
ObjectReference Function GetPool() Global
	Return Game.GetFormFromFile(0x0F0440, BSC_Hall.PluginName()) as ObjectReference
EndFunction

; A quest that starts with the game does not always start in a save made before it existed.
BSC_Bather Function Wake() Global
	BSC_Bather Bather = Get()
	If Bather && !Bather.IsRunning()
		Bather.Start()
	EndIf
	Return Bather
EndFunction

; Asked by the player alias when a game is loaded: the clothes are never left behind.
Function Loaded()
	If GetState() != ""
		RegisterForSingleUpdate(1.0)
	EndIf
EndFunction

; Asked by the boxes over the baths as the player comes into their room: someone may have walked there from a bath while nobody was in either to see them.
Function Look() Global
	BSC_Bather Bather = Wake()
	If Bather
		Bather.WatchPeople()
	EndIf
EndFunction

Function WatchPeople()
	BSC_BathPeople People = GetAlias(0) as BSC_BathPeople
	If People
		People.Watch()
	EndIf
EndFunction

; Asked by the water. Not deep enough yet, maybe, and the trigger of another mod may be undressing the player right now: a moment first.
Function Enter()
	GoToState("Stepping")
	RegisterForSingleUpdate(0.5)
EndFunction

; Out of the water, unless they stepped in again in the meantime: the trigger does not tell twice.
Function Rest()
	GoToState("")
	If IsAround()
		Enter()
	EndIf
EndFunction

State Stepping
	Function Enter()
	EndFunction

	Event OnUpdate()
		If !IsAround()
			Rest()
			Return
		EndIf
		If IsUndressedByOther()
			GoToState("LeftToOther")
		ElseIf IsWanted() && IsInWater() && CanUndress()
			GoToState("Undressed")
			TakeOff()
		EndIf
		RegisterForSingleUpdate(1.0)
	EndEvent
EndState

State Undressed
	Function Enter()
	EndFunction

	Event OnUpdate()
		; Nothing fits a werewolf: the clothes wait for them to be themselves again.
		If (!IsWanted() || !IsAround()) && IsHuman()
			PutOn()
			GoToState("Dressing")
		EndIf
		RegisterForSingleUpdate(1.0)
	EndEvent
EndState

; The game has had the time to dress the player.
State Dressing
	Function Enter()
	EndFunction

	Event OnUpdate()
		PutOnMissing()
		; Whoever came along through the same door.
		WatchPeople()
		Rest()
	EndEvent
EndState

; Diziet's mod, whose own option undresses the player. It dresses them again when they step out of the water, not when a door takes them away.
State LeftToOther
	Function Enter()
	EndFunction

	Event OnUpdate()
		If IsAround()
			RegisterForSingleUpdate(1.0)
			Return
		EndIf
		If IsUndressedByOther()
			Game.GetPlayer().DispelSpell(Game.GetFormFromFile(0x000819, BSC_BathPeople.OtherName()) as Spell)
		EndIf
		Rest()
	EndEvent
EndState

; ---- Where the player is, and what they want

Bool Function IsInWater()
	Return IsUnder(Surface)
EndFunction

Bool Function IsAround()
	Return IsUnder(Brim)
EndFunction

; In the cell of the second bath too, nothing else is as low.
Bool Function IsUnder(Float afHeight)
	Actor Player = Game.GetPlayer()
	Cell Here = Player.GetParentCell()
	If Here == BathCell
		Return Player.GetPositionZ() < afHeight
	EndIf
	ObjectReference Pool = GetPool()
	Return Here && Pool && Here == Pool.GetParentCell() && Player.GetPositionZ() < Pool.GetPositionZ() + afHeight - Surface
EndFunction

Bool Function IsWanted()
	GlobalVariable Switch = GetSwitch()
	Return Switch && Switch.GetValueInt() == 1
EndFunction

; Werewolves and vampire lords are no people for the game.
Bool Function IsHuman()
	Return Game.GetPlayer().GetRace().HasKeywordString("ActorTypeNPC")
EndFunction

Bool Function CanUndress()
	Actor Player = Game.GetPlayer()
	If Player.IsInCombat() || !IsHuman()
		Return False
	EndIf
	; The health that the clothes give goes with them: never the last of it.
	Float Given = Player.GetActorValueMax("Health") - Player.GetBaseActorValue("Health")
	Return Player.GetActorValue("Health") > Given + 1.0
EndFunction

Bool Function IsUndressedByOther()
	If !Game.IsPluginInstalled(BSC_BathPeople.OtherName())
		Return False
	EndIf
	MagicEffect Other = Game.GetFormFromFile(0x000817, BSC_BathPeople.OtherName()) as MagicEffect
	Return Other && Game.GetPlayer().HasMagicEffect(Other)
EndFunction

; ---- Clothes

; Head, hair, body, hands, forearms, feet, calves, shield, cloak, backpack, outer pelvis. Jewelry, circlets and weapons stay on, and so does
; what other mods put in the other slots.
Int[] Function GetSlots()
	Int[] Slots = New Int[11]
	Slots[0] = 0x00000001
	Slots[1] = 0x00000002
	Slots[2] = 0x00000004
	Slots[3] = 0x00000008
	Slots[4] = 0x00000010
	Slots[5] = 0x00000080
	Slots[6] = 0x00000100
	Slots[7] = 0x00000200
	Slots[8] = 0x00010000
	Slots[9] = 0x00020000
	Slots[10] = 0x00080000
	Return Slots
EndFunction

; Everything is noted before the first piece comes off: one piece may take another one with it.
Function TakeOff()
	Actor Player = Game.GetPlayer()
	Int[] Slots = GetSlots()
	Worn = New Form[11]
	WornIds = New Int[11]
	Int Index = 0
	While Index < Slots.Length
		Form Piece = Player.GetWornForm(Slots[Index])
		If Piece && Worn.Find(Piece) < 0 && IsClothing(Piece)
			WornIds[Index] = Player.GetWornItemId(Slots[Index])
			Worn[Index] = Piece
		EndIf
		Index += 1
	EndWhile

	Index = 0
	While Index < Worn.Length
		If Worn[Index]
			Player.UnequipItemEx(Worn[Index])
		EndIf
		Index += 1
	EndWhile
EndFunction

; Not the skins, bodies and hair that other mods put on the player, nor what they ask to leave on.
Bool Function IsClothing(Form akPiece)
	Return akPiece as Armor && akPiece.IsPlayable() && akPiece.GetName() != "" && !akPiece.HasKeywordString("SexLabNoStrip")
EndFunction

Function PutOn()
	Actor Player = Game.GetPlayer()
	Int Index = 0
	While Index < Worn.Length
		If IsMissing(Worn[Index] as Armor)
			Player.EquipItemById(Worn[Index], WornIds[Index], 0, False, False)
		EndIf
		Index += 1
	EndWhile
EndFunction

; The piece itself was not found again: one of the same kind, rather than nothing.
Function PutOnMissing()
	Actor Player = Game.GetPlayer()
	Int Index = 0
	While Index < Worn.Length
		If IsMissing(Worn[Index] as Armor)
			Player.EquipItemEx(Worn[Index], 0, False, False)
		EndIf
		Worn[Index] = None
		Index += 1
	EndWhile
EndFunction

; What the player put on in the meantime stays on, and what they no longer have is gone.
Bool Function IsMissing(Armor akPiece)
	Actor Player = Game.GetPlayer()
	If !akPiece || Player.GetItemCount(akPiece) == 0 || Player.GetWornForm(akPiece.GetSlotMask())
		Return False
	EndIf
	Return !akPiece.IsShield() || HasFreeHand()
EndFunction

; Room for a shield: nothing in the left hand, and no weapon that takes both.
Bool Function HasFreeHand()
	Actor Player = Game.GetPlayer()
	Int Held = Player.GetEquippedItemType(1)
	Return !Player.GetEquippedObject(0) && Held != 5 && Held != 6 && Held != 7 && Held != 12
EndFunction
