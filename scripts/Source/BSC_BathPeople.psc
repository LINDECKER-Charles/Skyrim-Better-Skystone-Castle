ScriptName BSC_BathPeople Extends ReferenceAlias
{The player: frees the people around them who left a bath without their clothes. The castle and Diziet's mod undress people with a spell, and
take it back when the trigger of the water sees them leave: it sees nothing when a door takes a follower away, or when the bath is drained.}

FormList Property Pools Auto
{Water of the real baths of the castle.}
Spell Property CastleSpell Auto
{What the castle undresses people with.}
MagicEffect Property CastleEffect Auto
Location Property Castle Auto
{Its grounds, with its rooms. Elsewhere, the other mod undresses people in baths that only it knows.}

; Seconds between two looks.
Float Property Interval = 5.0 AutoReadOnly
; Looks after the last sign of someone in a bath: a follower comes through a door after the player, and is not there at the first one.
Int Property Looks = 6 AutoReadOnly
; Around the middle of a pool: up to the far corners of the widest trigger, the one of the Dining Hall (721).
Float Property PoolReach = 750.0 AutoReadOnly

Int Left

; Diziet's Player Home Bath Undressing: optional.
String Function OtherName() Global
	Return "dz_undress_common.esp"
EndFunction

Event OnInit()
	WatchIn(2.0)
EndEvent

Event OnPlayerLoadGame()
	(GetOwningQuest() as BSC_Bather).Loaded()
	WatchIn(2.0)
EndEvent

; One look is enough on the road: nobody comes out of a bath there.
Event OnLocationChange(Location akOldLoc, Location akNewLoc)
	If IsCastle(akOldLoc) || IsCastle(akNewLoc)
		Watch()
	ElseIf Left < 1
		Left = 1
		RegisterForSingleUpdate(Interval)
	EndIf
EndEvent

Bool Function IsCastle(Location akWhere)
	Return akWhere && (akWhere == Castle || Castle.IsChild(akWhere))
EndFunction

Function Watch()
	WatchIn(Interval)
EndFunction

Function WatchIn(Float afSeconds)
	Left = Looks
	RegisterForSingleUpdate(afSeconds)
EndFunction

Event OnUpdate()
	If FreeAll()
		Left = Looks
	EndIf
	Left -= 1
	If Left > 0
		RegisterForSingleUpdate(Interval)
	EndIf
EndEvent

; True as long as someone is still in a bath, undressed: they are looked at again.
Bool Function FreeAll()
	Spell OtherSpell = None
	MagicEffect OtherEffect = None
	FormList Undressed = None
	If Game.GetPlayer().IsInLocation(Castle) && Game.IsPluginInstalled(OtherName())
		OtherSpell = Game.GetFormFromFile(0x000801, OtherName()) as Spell
		OtherEffect = Game.GetFormFromFile(0x000800, OtherName()) as MagicEffect
		Undressed = Game.GetFormFromFile(0x000821, OtherName()) as FormList
	EndIf

	; kNPC, the base object of people, and kCharacter, people themselves: which one the filter wants is not written anywhere.
	Cell Here = Game.GetPlayer().GetParentCell()
	Bool Bathing = FreeCell(Here, 43, OtherSpell, OtherEffect)
	If FreeCell(Here, 62, OtherSpell, OtherEffect)
		Bathing = True
	EndIf

	; Its own list also has the ones who are not in the cell of the player.
	If Undressed
		Int Index = Undressed.GetSize()
		While Index > 0
			Index -= 1
			If Free(Undressed.GetAt(Index) as Actor, OtherSpell, OtherEffect)
				Bathing = True
			EndIf
		EndWhile
	EndIf
	Return Bathing
EndFunction

Bool Function FreeCell(Cell akCell, Int aiType, Spell akOtherSpell, MagicEffect akOtherEffect)
	Bool Bathing = False
	If akCell
		Int Index = akCell.GetNumRefs(aiType)
		While Index > 0
			Index -= 1
			If Free(akCell.GetNthRef(Index, aiType) as Actor, akOtherSpell, akOtherEffect)
				Bathing = True
			EndIf
		EndWhile
	EndIf
	Return Bathing
EndFunction

; Both spells dress their target again when they end. True when this one is rightly undressed.
; Whoever is not loaded waits for another look: the game would not dress them.
Bool Function Free(Actor akWho, Spell akOtherSpell, MagicEffect akOtherEffect)
	If !akWho
		Return False
	EndIf
	Bool ByCastle = akWho.HasMagicEffect(CastleEffect)
	Bool ByOther = akOtherEffect && akWho.HasMagicEffect(akOtherEffect)
	If (!ByCastle && !ByOther) || akWho == Game.GetPlayer() || akWho.IsDead() || !akWho.Is3DLoaded()
		Return False
	EndIf
	If IsInBath(akWho)
		Return True
	EndIf

	If ByCastle
		akWho.DispelSpell(CastleSpell)
	EndIf
	If ByOther
		akWho.DispelSpell(akOtherSpell)
	EndIf
	Return False
EndFunction

Bool Function IsInBath(Actor akWho)
	Int Index = Pools.GetSize()
	While Index > 0
		Index -= 1
		If IsNear(akWho, Pools.GetAt(Index) as ObjectReference)
			Return True
		EndIf
	EndWhile
	Return False
EndFunction

Bool Function IsNear(Actor akWho, ObjectReference akPool)
	If !akPool || akPool.IsDisabled()
		Return False
	EndIf
	WorldSpace World = akWho.GetWorldSpace()
	If akPool.GetParentCell() != akWho.GetParentCell() && (!World || World != akPool.GetWorldSpace())
		Return False
	EndIf
	Return akWho.GetDistance(akPool) < PoolReach
EndFunction
