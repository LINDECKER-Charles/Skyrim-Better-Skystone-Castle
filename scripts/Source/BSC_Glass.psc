ScriptName BSC_Glass Hidden
{Turns pieces into glass: the empty places of the Collection Hall, the samples of the showroom. A texture set cannot do it: opacity
belongs to the material of a mesh, and these meshes are not ours. powerofthree's Papyrus Extender can copy the material of another
reference; without it, the pieces keep their opaque texture. Kept apart from BSC_Hall, so that nothing else depends on that mod.}

Bool Function IsSupported() Global
	Return SKSE.GetPluginVersion("powerofthree's Papyrus Extender") > 0
EndFunction

; An empty place of the Collection Hall: the templates are BSC_PlainTemplateRef and BSC_GlassTemplateRef.
; Never call it twice at once on one place: see BSC_CollectionSpot.
Bool Function Glaze(ObjectReference akSpot) Global
	If !IsSupported()
		Return False
	EndIf
	ObjectReference Plain = Game.GetFormFromFile(0x000F03, BSC_Hall.PluginName()) as ObjectReference
	ObjectReference Glass = Game.GetFormFromFile(0x000F04, BSC_Hall.PluginName()) as ObjectReference
	Return GlazeWith(akSpot, Plain, Glass)
EndFunction

; Same, with the templates of another room: they must be in the room of the piece, since only a loaded one can be copied.
; Returns whether the 3D of the piece was turned to glass. Never call it twice at once on one piece: see BSC_GlassPiece.
Bool Function GlazeWith(ObjectReference akPiece, ObjectReference akPlain, ObjectReference akGlass) Global
	; BSC_CastClear
	TextureSet Clear = Game.GetFormFromFile(0x000898, BSC_Hall.PluginName()) as TextureSet
	If !IsSupported() || !akPiece || !akPlain || !akGlass || !Clear
		Return False
	EndIf

	; The templates load with the room, not always before its pieces.
	Int Tries = 20
	While Tries > 0 && akPiece.Is3DLoaded() && !(akPlain.Is3DLoaded() && akGlass.Is3DLoaded())
		Utility.Wait(0.5)
		Tries -= 1
	EndWhile

	String Cleared = Clear.GetNthTexturePath(0)
	If Cleared == "" || !akPiece.Is3DLoaded() || !akPlain.Is3DLoaded() || !akGlass.Is3DLoaded()
		Return False
	EndIf
	; Every lit shape with normals turns to glass, whatever it wears: a mesh replacer or a texture replacer of the player
	; would otherwise show through. Effect shaders are left as they are. A shape that already has the shader type of the
	; template is skipped, so all of them become plain (0) before they become glass (1). Texture 8 is unused: it is the one
	; kept from the piece, all the others come from the template.
	; The shapes that wear BSC_CastClear (leaves, symbols) go first and keep that see-through diffuse (texture 0): already
	; glass, they are passed by when everything else turns to glass.
	PO3_SKSEFunctions.SetShaderType(akPiece, akPlain, Cleared, 0, 0, False, False)
	PO3_SKSEFunctions.SetShaderType(akPiece, akPlain, "", 0, 8, False, False)
	PO3_SKSEFunctions.SetShaderType(akPiece, akGlass, Cleared, 1, 0, False, False)
	PO3_SKSEFunctions.SetShaderType(akPiece, akGlass, "", 1, 8, False, False)
	Return True
EndFunction

; Hides what cannot turn to glass: a shape without normals or with an effect shader. The name is the one of a shape or of a node, in the
; mesh; of several that share it, the first one only. Lost with the 3D, as the glass is.
Function Hide(ObjectReference akPiece, String asShape) Global
	If asShape != "" && akPiece.Is3DLoaded()
		PO3_SKSEFunctions.ToggleChildNode(akPiece, asShape, True)
	EndIf
EndFunction

; The glass of a place of the Great Library, see-through by itself: the one shape of its model, which each of them names alike. The rest of the model stays, with
; what the crosshair meets.
Function ShowBook(ObjectReference akPlace, Bool abShown) Global
	If IsSupported() && akPlace.Is3DLoaded()
		PO3_SKSEFunctions.ToggleChildNode(akPlace, "Glass 0", !abShown)
	EndIf
EndFunction

; Has every place of the Great Library look at the level of detail. akVisitor is in the room: nothing lists the places, only the room knows them.
Function AskPlaces(ObjectReference akVisitor) Global
	If !IsSupported()
		Return
	EndIf
	; Activators, as far as the room goes.
	ObjectReference[] All = PO3_SKSEFunctions.FindAllReferencesOfFormType(akVisitor, 24, 30000.0)
	Int Index = All.Length
	While Index > 0
		Index -= 1
		BSC_LibraryPlace Place = All[Index] as BSC_LibraryPlace
		If Place
			Place.RegisterForSingleUpdate(0.1)
		EndIf
	EndWhile
EndFunction
