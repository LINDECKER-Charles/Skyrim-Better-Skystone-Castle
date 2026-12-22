ScriptName BSC_Glass Hidden
{Turns the empty places of the Collection Hall into glass. A texture set cannot do it: opacity belongs to the material of a
mesh, and these meshes are other mods'. powerofthree's Papyrus Extender can copy the material of another reference; without
it, the places keep their opaque texture. Kept apart from BSC_Hall, so that nothing else depends on that mod.}

Bool Function IsSupported() Global
	Return SKSE.GetPluginVersion("powerofthree's Papyrus Extender") > 0
EndFunction

; BSC_PlainTemplateRef, BSC_GlassTemplateRef, BSC_CastClear
; Returns whether the 3D of the place was turned to glass. Never call it twice at once on one place: see BSC_CollectionSpot.
Bool Function Glaze(ObjectReference akSpot) Global
	If !IsSupported()
		Return False
	EndIf
	ObjectReference Plain = Game.GetFormFromFile(0x000F03, BSC_Hall.PluginName()) as ObjectReference
	ObjectReference Glass = Game.GetFormFromFile(0x000F04, BSC_Hall.PluginName()) as ObjectReference
	TextureSet Clear = Game.GetFormFromFile(0x000898, BSC_Hall.PluginName()) as TextureSet
	If !Plain || !Glass || !Clear
		Return False
	EndIf

	; The templates load with the room, not always before its places.
	Int Tries = 20
	While Tries > 0 && akSpot.Is3DLoaded() && !(Plain.Is3DLoaded() && Glass.Is3DLoaded())
		Utility.Wait(0.5)
		Tries -= 1
	EndWhile

	String Cleared = Clear.GetNthTexturePath(0)
	If Cleared == "" || !akSpot.Is3DLoaded() || !Plain.Is3DLoaded() || !Glass.Is3DLoaded()
		Return False
	EndIf
	; Every lit shape with normals turns to glass, whatever it wears: a mesh replacer or a texture replacer of the player
	; would otherwise show through. Effect shaders are left as they are. A shape that already has the shader type of the
	; template is skipped, so all of them become plain (0) before they become glass (1). Texture 8 is unused: it is the one
	; kept from the place, all the others come from the template.
	; The shapes that wear BSC_CastClear (leaves, symbols) go first and keep that see-through diffuse (texture 0): already
	; glass, they are passed by when everything else turns to glass.
	PO3_SKSEFunctions.SetShaderType(akSpot, Plain, Cleared, 0, 0, False, False)
	PO3_SKSEFunctions.SetShaderType(akSpot, Plain, "", 0, 8, False, False)
	PO3_SKSEFunctions.SetShaderType(akSpot, Glass, Cleared, 1, 0, False, False)
	PO3_SKSEFunctions.SetShaderType(akSpot, Glass, "", 1, 8, False, False)
	Return True
EndFunction
