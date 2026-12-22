ScriptName BSC_SkyRoom Extends ObjectReference
{Walk-in box of the Skyshard Observatory. The room stays dark until the player walks in: then the sky, the beam, both maps and
their lights come on, and the Skyshard map of a patch lights its crystals. All of it goes dark again once the player has left.}

ObjectReference Property LitMarker Auto
{Enable parent of everything that lights up. Persistent and initially disabled: its state is the only record of the room being lit.}
Sound Property LightUpSound Auto
Float Property HalfWidth Auto
{Half the size of the box along x, as in its primitive: Papyrus cannot read the primitive itself.}
Float Property HalfLength Auto
{Along y.}
Float Property HalfHeight Auto
{Along z.}

; Long enough for a step back and forth over the edge of the box not to make the room blink.
Float Property LeaveDelay = 1.5 AutoReadOnly

; BSC_SkyRoomLitMarker. True while an exhibit stands in the observatory and the player has not lit it.
Bool Function IsDark(ObjectReference akExhibit) Global
	ObjectReference Marker = Game.GetFormFromFile(0x00100A, BSC_Hall.PluginName()) as ObjectReference
	Return Marker && Marker.IsDisabled() && akExhibit.GetParentCell() == Marker.GetParentCell()
EndFunction

Event OnTriggerEnter(ObjectReference akActionRef)
	If akActionRef == Game.GetPlayer()
		LightUp(True)
	EndIf
EndEvent

Event OnTriggerLeave(ObjectReference akActionRef)
	If akActionRef == Game.GetPlayer()
		RegisterForSingleUpdate(LeaveDelay)
	EndIf
EndEvent

Event OnUpdate()
	If GetTriggerObjectCount() == 0 || !Holds(Game.GetPlayer())
		Darken()
	EndIf
EndEvent

; A save loaded inside the room fires no OnTriggerEnter. One made while the room was lit must not leave it lit for a player who
; arrives through the door.
Event OnCellAttach()
	If Holds(Game.GetPlayer())
		LightUp(False)
	Else
		Darken()
	EndIf
EndEvent

Event OnCellDetach()
	Darken()
EndEvent

Bool Function Holds(ObjectReference akRef)
	If akRef.GetParentCell() != GetParentCell()
		Return False
	EndIf
	Return Math.Abs(akRef.GetPositionX() - GetPositionX()) <= HalfWidth && Math.Abs(akRef.GetPositionY() - GetPositionY()) <= HalfLength \
		&& Math.Abs(akRef.GetPositionZ() - GetPositionZ()) <= HalfHeight
EndFunction

Function LightUp(Bool abWithSound)
	If LitMarker.IsEnabled()
		Return
	EndIf
	LitMarker.EnableNoWait()
	If abWithSound
		LightUpSound.Play(Self)
	EndIf
	ShowShards(True)
EndFunction

Function Darken()
	If LitMarker.IsDisabled()
		Return
	EndIf
	LitMarker.DisableNoWait()
	ShowShards(False)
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
