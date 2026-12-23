ScriptName BSC_Hall Hidden
{State shared by every exhibit of the Collection Hall. It is looked up by FormID instead of being a property, so chests
and maps already stored in a save find it too.}

String Function PluginName() Global
	Return "BetterSkystoneCastle.esp"
EndFunction

; 00SkystoneExtLocation: the courtyard. The castle, and every room of this mod, is a location inside it.
Bool Function IsInCastle(Actor akWho) Global
	Location Castle = Game.GetFormFromFile(0x3EEDE2, "SkystoneCastle.esp") as Location
	Return Castle && akWho.IsInLocation(Castle)
EndFunction

; BSC_PreviewAll
Bool Function IsPreviewing() Global
	GlobalVariable PreviewAll = Game.GetFormFromFile(0x000862, PluginName()) as GlobalVariable
	Return PreviewAll && PreviewAll.GetValueInt() == 1
EndFunction

; BSC_GalleryEntrance
; A save made in a previous layout of the hall leaves the player where that hall used to be: in the void, more than 8000 units from this marker. The whole
; gallery is within that distance of it: a room built beyond would throw the player out.
Function BringPlayerBack() Global
	Actor Player = Game.GetPlayer()
	ObjectReference Entrance = Game.GetFormFromFile(0x0F0082, PluginName()) as ObjectReference
	If Entrance && Player.GetParentCell() == Entrance.GetParentCell() && Player.GetDistance(Entrance) > 8000.0
		Player.MoveTo(Entrance)
	EndIf
EndFunction

; BSC_ArcanaeumEntrance, in the Great Library
ObjectReference Function Arcanaeum() Global
	Return Game.GetFormFromFile(0x0F0060, PluginName()) as ObjectReference
EndFunction

; Until 2026-12-23 the Skyshard Arcanaeum was a room at the north end of the Collection Hall, in the same cell: a save made there leaves the player
; in the void. Nothing of the hall stands in that corner any more. True when the player was there: moving takes a moment, during which the player
; still seems to be in the hall.
Bool Function LeaveFormerArcanaeum() Global
	Actor Player = Game.GetPlayer()
	ObjectReference HallEntrance = Game.GetFormFromFile(0x00095F, PluginName()) as ObjectReference
	ObjectReference Entrance = Arcanaeum()
	If !HallEntrance || !Entrance || Player.GetParentCell() != HallEntrance.GetParentCell() || Player.GetPositionY() < 13056.0 || Player.GetPositionX() > 10240.0
		Return False
	EndIf
	BSC_Travel.MovePartyTo(Entrance)
	Return True
EndFunction

; BSC_SkyRoomEntrance, in what is left of the Skyshard Observatory
; A save made in that room leaves the player there, with no door: the Skyshard Arcanaeum took its place. The followers left there leave it
; too, wherever the player is: nobody could go back for the one who was told to wait.
Function LeaveObservatory() Global
	ObjectReference Former = Game.GetFormFromFile(0x001009, PluginName()) as ObjectReference
	ObjectReference Entrance = Arcanaeum()
	If !Former || !Entrance
		Return
	EndIf
	BSC_Travel.FetchFollowers(Former.GetParentCell(), Entrance)
	If Game.GetPlayer().GetParentCell() == Former.GetParentCell()
		Game.GetPlayer().MoveTo(Entrance)
	EndIf
EndFunction

; The meshes of the collectibles are loose clutter: without this they can be knocked over.
Function Freeze(ObjectReference akExhibit) Global
	If akExhibit.Is3DLoaded()
		akExhibit.SetMotionType(akExhibit.Motion_Keyframed, True)
	EndIf
EndFunction

; BSC_Exhibits
FormList Function Exhibits() Global
	Return Game.GetFormFromFile(0x000863, PluginName()) as FormList
EndFunction

Function SignUp(ObjectReference akExhibit) Global
	FormList List = Exhibits()
	If List && !List.HasForm(akExhibit)
		List.AddForm(akExhibit)
	EndIf
EndFunction
