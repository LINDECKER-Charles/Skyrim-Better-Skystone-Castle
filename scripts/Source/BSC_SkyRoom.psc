ScriptName BSC_SkyRoom Extends ObjectReference
{Walk-in box of the Skyshard Observatory. The room stays dark until the player walks in: then the sky, the beam, both maps and
their lights come on, and the Skyshard map of a patch lights its crystals. All of it stays lit until the player leaves the room, and is dark
again on the next visit.}

ObjectReference Property LitMarker Auto
{Enable parent of everything that lights up. Persistent and initially disabled: its state is the only record of the room being lit.}
Sound Property LightUpSound Auto
Float Property HalfWidth Auto
{Half the size of the box along x, as the file stores it: half of the Bounds that Mutagen and the YAML give. Papyrus cannot read the primitive itself.}
Float Property HalfLength Auto
{Along y.}
Float Property HalfHeight Auto
{Along z.}

; Radius of the player's capsule: the box counts the capsule, Holds() only the position.
Float Property Reach = 64.0 AutoReadOnly

; BSC_SkyRoomLitMarker. True while an exhibit stands in the observatory and the player has not lit it.
Bool Function IsDark(ObjectReference akExhibit) Global
	ObjectReference Marker = Game.GetFormFromFile(0x00100A, BSC_Hall.PluginName()) as ObjectReference
	Return Marker && Marker.IsDisabled() && akExhibit.GetParentCell() == Marker.GetParentCell()
EndFunction

; What the player asks for: set by the events only, kept in the save. Apply() runs again until it has applied the latest value, so a late
; dark request cannot outlive a newer lit one.
Bool Wanted = False

Event OnTriggerEnter(ObjectReference akActionRef)
	If akActionRef == Game.GetPlayer()
		Wanted = True
		Apply(True)
	EndIf
EndEvent

; Stepping out of the box keeps the room lit: only leaving the cell darkens it. A save loaded inside the box fires no OnTriggerEnter; a player
; who arrives through the door finds the room as the last visit left it, that is dark. Applied in any case: no crystal outlives a visit.
Event OnCellAttach()
	If Holds(Game.GetPlayer())
		Wanted = True
	EndIf
	Apply(False)
EndEvent

Event OnCellDetach()
	Wanted = False
	Apply(False)
EndEvent

Bool Function Holds(ObjectReference akRef)
	If akRef.GetParentCell() != GetParentCell()
		Return False
	EndIf
	Return Math.Abs(akRef.GetPositionX() - GetPositionX()) <= HalfWidth + Reach && Math.Abs(akRef.GetPositionY() - GetPositionY()) <= HalfLength + Reach \
		&& Math.Abs(akRef.GetPositionZ() - GetPositionZ()) <= HalfHeight + Reach
EndFunction

; The crystals are set even when the marker already is: a pass cut short may have left them otherwise.
Function Apply(Bool abWithSound)
	Bool Done = !Wanted
	While Done != Wanted
		Done = Wanted
		If Done
			If LitMarker.IsDisabled()
				LitMarker.EnableNoWait()
				If abWithSound
					LightUpSound.Play(Self)
				EndIf
			EndIf
		ElseIf LitMarker.IsEnabled()
			LitMarker.DisableNoWait()
		EndIf
		ShowShards(Done)
	EndWhile
EndFunction

; The map belongs to a patch: it signed up in BSC_Exhibits, and the main plugin knows nothing else of it. One that has not signed up
; yet asks IsDark() itself when it does.
Function ShowShards(Bool abLit)
	FormList Exhibits = BSC_Hall.Exhibits()
	If !Exhibits
		Return
	EndIf
	Cell Room = GetParentCell()
	Int Index = Exhibits.GetSize()
	While Index > 0
		Index -= 1
		BSC_SkyshardMap ShardMap = Exhibits.GetAt(Index) as BSC_SkyshardMap
		If ShardMap && ShardMap.GetParentCell() == Room
			ShardMap.Light(abLit)
		EndIf
	EndWhile
EndFunction
