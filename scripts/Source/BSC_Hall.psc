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

; BSC_HallEntrance
; A save made in a previous layout of the hall leaves the player where that hall used to be: in the void.
Function BringPlayerBack() Global
	Actor Player = Game.GetPlayer()
	ObjectReference Entrance = Game.GetFormFromFile(0x00095F, PluginName()) as ObjectReference
	If Entrance && Player.GetParentCell() == Entrance.GetParentCell() && Player.GetDistance(Entrance) > 8000.0
		Player.MoveTo(Entrance)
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
