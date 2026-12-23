ScriptName BSC_LastVisit Extends ObjectReference
{Carries what the player left in a room that is given up to the entrance of the gallery, while he visits it: the game only tells what a room holds while he is
in it. The room counts as emptied when a second count, made with the player still there, finds nothing of his. Until then every visit starts again: whatever
goes wrong, his things stay where he can reach them.}

ObjectReference Property Chest Auto
{In the gallery, shown once it holds something.}
Bool Property Done Auto Hidden
{Nothing of his is left.}
Bool Property Left Auto Hidden
{He left since the visit began: what was counted is worth nothing.}
Int Property Laid Auto Hidden
{How many things lie by the chest.}
Int Property Unsure Auto Hidden
{Stands that did not say whether they hold something.}

Float Property FirstRow = 110.0 AutoReadOnly
{From the chest to the nearest thing laid by it.}

Bool Busy ; a visit is being worked on
Int Visit ; grows with each one: an older one, that a saved game brought back, stops at its next step

Event OnCellAttach()
	Begin()
EndEvent

Event OnCellDetach()
	Left = True
EndEvent

; Away from whoever asks: a visit takes its time.
Event OnUpdate()
	Begin()
EndEvent

Bool Function IsHere()
	Return Game.GetPlayer().GetParentCell() == GetParentCell()
EndFunction

Function Begin()
	If Done || !Chest
		Return
	EndIf
	If SKSE.GetVersion() == 0
		Debug.Notification("Without SKSE64, what I left here cannot be carried to the gallery: this room stays open.")
		Return
	EndIf
	Visit += 1
	Int Mine = Visit
	; One that died with its saved game never lets go.
	Int Tries = 100
	While Busy && Tries > 0
		Tries -= 1
		Utility.Wait(0.1)
	EndWhile
	If Mine != Visit
		Return
	EndIf
	Busy = True
	Left = False
	; The scripts of the game hang the weapons and dress the mannequins again on each arrival: they go first.
	Utility.Wait(2.0)
	Unsure = 0
	Carry(GetParentCell(), Mine)
	Utility.Wait(1.0)
	Int Rest = CountRest(GetParentCell()) + Unsure
	If GoesOn(Mine)
		Done = Rest == 0
	EndIf
	If Chest.GetNumItems() > 0
		Chest.Enable()
	EndIf
	Busy = False
	If Mine == Visit
		Tell()
	EndIf
EndFunction

; Nothing is asked of the game after Left and Visit are read: they cannot change before the answer is used.
Bool Function GoesOn(Int aiVisit)
	Bool Attached = GetParentCell().IsAttached()
	Return Attached && !Left && Visit == aiVisit
EndFunction

; Below, what each room has of its own.

Function Carry(Cell akRoom, Int aiVisit)
	Gather(akRoom, aiVisit)
	SendPeople(akRoom, aiVisit)
EndFunction

; What is still there, once everything was carried.
Int Function CountRest(Cell akRoom)
	Return CountLoose(akRoom)
EndFunction

; Whether what stands there is in the room that is given up.
Bool Function IsInside(ObjectReference akPiece)
	Return True
EndFunction

Function Tell()
EndFunction

; Two rooms bring their things to the same chest: the second lays its own between those of the first.
Float Function Shift()
	Return 0.0
EndFunction

; Kinds of things that lie about, one after the other. 0 past the last one.
Int Function KindOf(Int aiIndex)
	If aiIndex == 0
		Return 41 ; weapons
	ElseIf aiIndex == 1
		Return 26 ; armor and jewels
	ElseIf aiIndex == 2
		Return 42 ; ammunition
	ElseIf aiIndex == 3
		Return 32 ; miscellaneous
	ElseIf aiIndex == 4
		Return 27 ; books
	ElseIf aiIndex == 5
		Return 46 ; potions and food
	ElseIf aiIndex == 6
		Return 30 ; ingredients
	ElseIf aiIndex == 7
		Return 52 ; soul gems
	ElseIf aiIndex == 8
		Return 45 ; keys
	ElseIf aiIndex == 9
		Return 23 ; scrolls
	ElseIf aiIndex == 10
		Return 31 ; torches
	EndIf
	Return 0
EndFunction

Function Gather(Cell akRoom, Int aiVisit)
	Int Kind = 0
	While KindOf(Kind) > 0
		Int Index = akRoom.GetNumRefs(KindOf(Kind))
		While Index > 0 && GoesOn(aiVisit)
			Index -= 1
			ObjectReference Piece = akRoom.GetNthRef(Index, KindOf(Kind))
			If IsLeftBehind(Piece)
				Lay(Piece)
			EndIf
		EndWhile
		Kind += 1
	EndWhile
EndFunction

Int Function CountLoose(Cell akRoom)
	Int Count = 0
	Int Kind = 0
	While KindOf(Kind) > 0
		Int Index = akRoom.GetNumRefs(KindOf(Kind))
		While Index > 0
			Index -= 1
			If IsLeftBehind(akRoom.GetNthRef(Index, KindOf(Kind)))
				Count += 1
			EndIf
		EndWhile
		Kind += 1
	EndWhile
	Return Count
EndFunction

; Beside the chest, as it is, and not in it: a heap of arrows or of gold is one thing on the floor, and nothing tells how much of it a chest would take.
; On the carpet, past the place where whoever comes in arrives and before the plants.
Function Lay(ObjectReference akPiece)
	akPiece.SetMotionType(1) ; a rack holds its weapon in the air: it falls again
	Int Row = (Laid / 5) % 5
	akPiece.MoveTo(Chest, 60.0 + 45.0 * (Laid % 5) + Shift(), FirstRow + 45.0 * Row + Shift(), 20.0 + 20.0 * (Laid / 25), False)
	Laid += 1
EndFunction

Bool Function IsLeftBehind(ObjectReference akPiece)
	Return akPiece && !akPiece.IsDisabled() && WasBrought(akPiece) && IsInside(akPiece)
EndFunction

; False for the scenery: placed by the castle or by this mod. The first two digits of a number say which plugin it comes from, and the next three when they are
; FE, for a light plugin. A thing made during the game starts with FF, and one that belongs elsewhere was carried here. In doubt, it is his.
Bool Function WasBrought(ObjectReference akPiece)
	Int Number = akPiece.GetFormID()
	Int Origin = Number / 0x1000000
	If Origin == -1
		Return !IsOfOurPatches((Number + 0x2000000) / 0x1000)
	EndIf
	Return Origin != GetFormID() / 0x1000000 && Origin != Game.GetFormFromFile(0x3EEDE2, "SkystoneCastle.esp").GetFormID() / 0x1000000
EndFunction

Bool Function IsOfOurPatches(Int aiLight)
	Return IsOf(aiLight, "GoldenEggs") || IsOf(aiLight, "HearthfireDolls") || IsOf(aiLight, "LovecraftBooks") || IsOf(aiLight, "MoreColorfulCollectibles") || IsOf(aiLight, "Skyshards", 0x804) || IsOf(aiLight, "UniqueTreasures") || IsOf(aiLight, "WorldOfDucky")
EndFunction

; By a record of that patch. None: the player does not have it.
Bool Function IsOf(Int aiLight, String asPatch, Int aiRecord = 0x800)
	Form Any = Game.GetFormFromFile(aiRecord, "BetterSkystoneCastle-" + asPatch + ".esp")
	Return Any && (Any.GetFormID() + 0x2000000) / 0x1000 == aiLight
EndFunction

; Followers told to wait, guests: nobody stays behind a door that closes.
Function SendPeople(Cell akRoom, Int aiVisit)
	ObjectReference Entrance = Game.GetFormFromFile(0x0F0082, BSC_Hall.PluginName()) as ObjectReference
	Int Index = akRoom.GetNumRefs(43)
	While Index > 0 && GoesOn(aiVisit)
		Index -= 1
		ObjectReference Who = akRoom.GetNthRef(Index, 43)
		If Who && Who != Game.GetPlayer() && !(Who as MannequinActivatorSCRIPT) && IsInside(Who)
			Who.MoveTo(Entrance)
		EndIf
	EndWhile
EndFunction
