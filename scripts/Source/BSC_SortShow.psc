ScriptName BSC_SortShow Extends ObjectReference
{What the player sees and hears while the castle sorts what he dropped: one of these stands at each place where that happens. Looked up by FormID, so that a chest
or a register that a save already holds finds it too. Both functions return at once, and do nothing in a plugin that does not have the place.
A few goods rise from the heap one after the other, turn around it as they go up, and fade away. They are pictures: nothing collides with them, nobody can take them.}

ObjectReference[] Property Goods Auto
{What rises, in this order. Disabled, and at rest, outside of a show.}
Sound[] Property Noises Auto
{The noise of each one as it leaves, in the same order.}
EffectShader Property Gleam Auto
{Around each one while it rises.}
ObjectReference Property Source Auto
{What the goods come out of. The noises come from there: this marker has no model, and cannot make any.}
Float Property Reach Auto
{How far the goods swing around this marker.}
Float Property Rise Auto
{How high they go above it.}

Float Property Tick = 0.5 AutoReadOnly Hidden
{Seconds between two steps.}
Int Property Fewest = 4 AutoReadOnly Hidden
{Steps during which goods leave, however short the sorting: the last one is gone two seconds and a half later.}
Int Property Most = 22 AutoReadOnly Hidden
{Steps after which no more goods leave when nobody says that the sorting is over: everything is gone before 15 seconds.}
Int Property Lap = 10 AutoReadOnly Hidden
{Steps before the same thing leaves again. It needs seven: five to rise, two to fade.}
Int Property Flight = 5 AutoReadOnly Hidden
{Steps that something takes to rise. It fades then.}

; None of these relies on an initial value.
Bool Asked       ; the sorting goes on
Bool Rang        ; what holds the goods is heard closing
Int Here         ; which place this is, as Play was told. Zero in a show that an older version began
Int Step         ; since the show began, 0 when there is none
Int Went         ; when the last of the goods left
Int Lasted       ; since it was last asked for
Bool Coming      ; the next step is on its way, or at work
Float Heard      ; when it was last asked for, or came
Int[] Left       ; step at which each of the goods left, 0 while it is at rest
Float MiddleX    ; where this marker stands
Float MiddleY
Float MiddleZ
; Changes when the show is cut short: a step that was waiting for the game then knows that it must not go on.
Int Turn

; The sorting cart of the crafting wing.
Int Function Cart() Global
	Return 0x0F0340
EndFunction

; The book return of the Great Library.
Int Function BookReturn() Global
	Return 0x0F0341
EndFunction

; The register at the entrance of the Collection Hall.
Int Function CollectionHall() Global
	Return 0x0F0342
EndFunction

; The register at the entrance of the Deep Armory.
Int Function DeepArmory() Global
	Return 0x0F0343
EndFunction

; When the sorting really begins: never while a menu holds the game still. A sorting that lasts may ask again as it goes: the show then lasts too.
Function Play(Int aiPlace) Global
	BSC_SortShow Show = Game.GetFormFromFile(aiPlace, BSC_Hall.PluginName()) as BSC_SortShow
	If Show
		Show.Ask(aiPlace)
	EndIf
EndFunction

; When it is over. The show ends by itself, not before it could be seen.
Function End(Int aiPlace) Global
	BSC_SortShow Show = Game.GetFormFromFile(aiPlace, BSC_Hall.PluginName()) as BSC_SortShow
	If Show
		Show.Release()
	EndIf
EndFunction

; The show goes on by itself, in OnUpdate: whoever sorts does not wait for it. A step that is asked for again is put off, so that this is done once; and once more when
; none has come for a while, for a show that lost its own. The clock starts again when a game is loaded.
Function Ask(Int aiPlace)
	Here = aiPlace
	Asked = True
	Rang = False
	Lasted = 0
	Float Now = Utility.GetCurrentRealTime()
	If !Coming || Now < Heard || Now - Heard > 3.0
		Coming = True
		Heard = Now
		RegisterForSingleUpdate(0.05)
	EndIf
EndFunction

Function Release()
	Asked = False
EndFunction

Event OnUpdate()
	Float Since = Utility.GetCurrentRealTime()
	Int Mine = Turn
	Heard = Since
	If !IsWatched()
		If Mine == Turn
			Clear()
		EndIf
		Return
	ElseIf Mine != Turn
		Return
	EndIf

	Step += 1
	Lasted += 1
	If !Left
		Left = new Int[10]
	EndIf
	If Step == 1
		; A save may keep the marker where an older version stood it: the show starts from the place of the plugin, as the goods do.
		MoveToMyEditorLocation()
		MiddleX = GetPositionX()
		MiddleY = GetPositionY()
		MiddleZ = GetPositionZ()
	EndIf
	Bool Goes = Lasted <= Most && (Asked || Lasted <= Fewest)
	Bool Flies = Advance(Mine)
	If Goes && Mine == Turn
		Leave((Step - 1) % Lap, Mine)
	ElseIf !Asked && !Rang && Mine == Turn && Step - Went >= Flight
		Rang = True
		Close()
	EndIf

	Float Pause = GetPause(Utility.GetCurrentRealTime() - Since)
	If Mine != Turn
		Return
	ElseIf Goes || Flies || (!Asked && !Rang)
		RegisterForSingleUpdate(Pause)
	Else
		Step = 0
		Coming = False
	EndIf
EndEvent

; The lid of the cart, or the cover of a register: heard once, when the last of the goods fades. Looked up by number, because a save keeps the sound that an older version
; had given to this marker.
Function Close()
	If Here
		Sound Closing = Game.GetFormFromFile(Here + 0x10, BSC_Hall.PluginName()) as Sound
		If Closing
			Closing.Play(Source)
		EndIf
	EndIf
EndFunction

; What is left of a step once the game has answered. Its clock starts again when a game is loaded.
Float Function GetPause(Float afSpent)
	If afSpent < 0.0
		Return Tick
	ElseIf afSpent > Tick - 0.1
		Return 0.1
	EndIf
	Return Tick - afSpent
EndFunction

; The player walked out, or the room is gone: nothing may stay in the air.
Event OnCellDetach()
	Clear()
EndEvent

Event OnCellAttach()
	Clear()
EndEvent

Bool Function IsWatched()
	Cell Room = GetParentCell()
	Return Room && Game.GetPlayer().GetParentCell() == Room
EndFunction

; One of the goods leaves. It goes back to its place first, while nobody sees it.
Function Leave(Int aiIndex, Int aiTurn)
	If aiIndex >= Goods.Length
		Return
	EndIf
	; On a weak computer half of the goods, or their noises alone.
	Int Level = BSC_Detail.Level()
	If Level >= 2 && aiIndex % 2 == 1
		Return
	EndIf
	Went = Step
	If Level < 3 && Left[aiIndex] == 0
		ObjectReference Good = Goods[aiIndex]
		Good.MoveToMyEditorLocation()
		If aiTurn != Turn
			Return
		EndIf
		Left[aiIndex] = Step
		Good.EnableNoWait(True)
	EndIf
	Noises[aiIndex].Play(Source)
EndFunction

; Takes every one of the goods that left one step further. True while there are some.
Bool Function Advance(Int aiTurn)
	Bool Any = False
	Int Index = 0
	While Index < Goods.Length && aiTurn == Turn
		If Left[Index] > 0
			Any = True
			Carry(Index, Step - Left[Index])
		EndIf
		Index += 1
	EndWhile
	Return Any
EndFunction

; Two lines that turn around the marker as they go up. Each takes a little longer than the two steps until the next one, so that nothing stops on the way.
; Something without its model yet cannot be moved: it then only shows and fades.
Function Carry(Int aiIndex, Int aiAge)
	ObjectReference Good = Goods[aiIndex]
	If aiAge == 1 && Good.Is3DLoaded()
		Send(Good, aiIndex * 60.0 + 30.0, 0.45, 140.0, GetSpeed(Reach, Rise * 0.45, 1.15))
		Gleam.Play(Good, 1.5)
	ElseIf aiAge == 3 && Good.Is3DLoaded()
		Send(Good, aiIndex * 60.0 + 120.0, 1.0, 280.0, GetSpeed(Reach * 1.41, Rise * 0.55, 1.5))
	ElseIf aiAge == Flight
		Good.DisableNoWait(True)
	ElseIf aiAge >= 7
		Left[aiIndex] = 0
	EndIf
EndFunction

Function Send(ObjectReference akGood, Float afAround, Float afShare, Float afTurned, Float afSpeed)
	Float ToX = MiddleX + Math.Cos(afAround) * Reach
	Float ToY = MiddleY + Math.Sin(afAround) * Reach
	akGood.TranslateTo(ToX, ToY, MiddleZ + Rise * afShare, 0.0, 0.0, afTurned, afSpeed)
EndFunction

Float Function GetSpeed(Float afFlat, Float afUp, Float afSeconds)
	Return Math.Sqrt(afFlat * afFlat + afUp * afUp) / afSeconds
EndFunction

; Whatever was going on, everything is hidden. What was on its way is stopped before its model goes.
Function Clear()
	Turn += 1
	UnregisterForUpdate()
	Asked = False
	Step = 0
	Coming = False
	Int Index = 0
	While Index < Goods.Length
		If Left && Left[Index] > 0
			Left[Index] = 0
			Goods[Index].StopTranslation()
		EndIf
		Goods[Index].DisableNoWait()
		Index += 1
	EndWhile
EndFunction
