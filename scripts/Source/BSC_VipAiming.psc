ScriptName BSC_VipAiming Extends ActiveMagicEffect
{Spell that sends the companion it hits to the VIP Quarters, and nobody else.}

BSC_VipQuarters Property House Auto

; The quest does the rest: this effect ends while the companion is on the way.
Event OnEffectStart(Actor akTarget, Actor akCaster)
	; A follower can learn the spells of the player.
	If akTarget && akCaster == Game.GetPlayer()
		House.SendAimed(akTarget)
	EndIf
EndEvent
