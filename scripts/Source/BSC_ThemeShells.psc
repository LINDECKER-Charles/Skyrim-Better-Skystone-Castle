ScriptName BSC_ThemeShells Extends ObjectReference
{Keeps the castle's own walls, floors and ceilings up. A version of this mod hid them behind copies that wore the textures of a theme; the copies are
gone, and a save made then still holds the castle's own walls as hidden. Until they are back, spare walls carry the player: the same models at the
same places, on markers that no such save knows and that the plugin starts on. They need no script to be there. This one turns the castle's walls on, and
takes the spare ones of a room away once both stand around the player.}

FormList Property Markers Auto
{The marker of the castle's own walls in each zone. They start on, and nothing turns them off any more.}
FormList Property Witnesses Auto
{Entry n is the list of some persistent pieces that follow marker n, far from one another: when they stand, so does the rest.}
Float Property Settle = 2.0 AutoReadOnly
{Seconds left to the other pieces once the witnesses stand.}
Float Property Later = 10.0 AutoReadOnly
{Seconds between two looks at the rooms whose spare walls are still there.}

; BSC_ThemeShellsRef: the literals are checked against the plugin by the audit and check-repo.
BSC_ThemeShells Function Get() Global
	Return Game.GetFormFromFile(0x0F0013, BSC_Hall.PluginName()) as BSC_ThemeShells
EndFunction

; By number, and not by a property: a save that knows this reference without them would leave new properties empty.
; Entry n is the marker of the spare walls of the zone of entry n of Markers, which may have more entries.
FormList Function Spares() Global
	Return Game.GetFormFromFile(0x0F0020, BSC_Hall.PluginName()) as FormList
EndFunction

; Entry n is to entry n of Spares what Witnesses is to Markers.
FormList Function SpareWitnesses() Global
	Return Game.GetFormFromFile(0x0F0021, BSC_Hall.PluginName()) as FormList
EndFunction

; For each room that was rebuilt, its door, inside, then where that door leads.
FormList Function WaysOut() Global
	Return Game.GetFormFromFile(0x0F0022, BSC_Hall.PluginName()) as FormList
EndFunction

; Turns the castle's own walls on, all of them, at once. Safe to call at any time, as often as wanted.
; abUntouched: they were never off, and the spare walls have nothing to carry.
Function Stand(Bool abUntouched = False)
	Int Index = Markers.GetSize()
	While Index > 0
		Index -= 1
		ObjectReference Marker = Markers.GetAt(Index) as ObjectReference
		If Marker
			Marker.EnableNoWait()
		EndIf
	EndWhile
	If abUntouched
		FormList Extra = Spares()
		Index = Extra.GetSize()
		While Index > 0
			Index -= 1
			(Extra.GetAt(Index) as ObjectReference).DisableNoWait()
		EndWhile
	Else
		RegisterForSingleUpdate(Later)
	EndIf
EndFunction

; One room at a time, when the player is in it: only what the game has built proves that the castle's walls came back. Nothing is urgent, both carry him.
Event OnUpdate()
	If !BSC_Hall.IsInCastle(Game.GetPlayer())
		RegisterForSingleUpdate(Later)
		Return
	EndIf
	FormList Extra = Spares()
	FormList Told = SpareWitnesses()
	Bool Left = False
	Int Index = Extra.GetSize()
	While Index > 0
		Index -= 1
		ObjectReference Spare = Extra.GetAt(Index) as ObjectReference
		If Spare && !Spare.IsDisabled()
			If !AllStand(Told.GetAt(Index) as FormList) || !HandOver(Index, Spare)
				Left = True
			EndIf
		EndIf
	EndWhile
	If Left
		RegisterForSingleUpdate(Later)
	EndIf
EndEvent

; The spare walls of the room stand. True when they are gone.
Bool Function HandOver(Int aiZone, ObjectReference akSpare)
	FormList Own = Witnesses.GetAt(aiZone) as FormList
	If AllStand(Own)
		Utility.Wait(Settle)
		If AllStand(Own)
			akSpare.DisableNoWait()
			Return True
		EndIf
	EndIf
	; Their marker is on and they did not follow: with the calls that wait, they catch up with it.
	ObjectReference Marker = Markers.GetAt(aiZone) as ObjectReference
	Marker.Disable()
	Marker.Enable()
	Return False
EndFunction

; Whether the game has built every piece of the list. Never for an empty one: nobody knows.
Bool Function AllStand(FormList akPieces)
	If !akPieces || akPieces.GetSize() == 0
		Return False
	EndIf
	Int Index = akPieces.GetSize()
	While Index > 0
		Index -= 1
		ObjectReference Piece = akPieces.GetAt(Index) as ObjectReference
		If !Piece || !Piece.Is3DLoaded()
			Return False
		EndIf
	EndWhile
	Return True
EndFunction

; For the first load of a version that rebuilt rooms, before anything else: whoever stood in one may have no floor there any more, and goes to its door.
Function LeaveRebuiltRooms()
	FormList Ways = WaysOut()
	ObjectReference Walker = Game.GetPlayer()
	Cell Here = Walker.GetParentCell()
	Int Index = Ways.GetSize() - 2
	While Here && Index >= 0
		If (Ways.GetAt(Index) as ObjectReference).GetParentCell() == Here
			Walker.MoveTo(Ways.GetAt(Index + 1) as ObjectReference)
			Return
		EndIf
		Index -= 2
	EndWhile
EndFunction
