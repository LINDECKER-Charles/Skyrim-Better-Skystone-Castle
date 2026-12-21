ScriptName BSC_VipSending Extends ActiveMagicEffect
{Power that sends the follower the player looks at to the VIP Quarters.}

BSC_VipQuarters Property House Auto

Event OnEffectStart(Actor akTarget, Actor akCaster)
	House.Send(Game.GetCurrentCrosshairRef() as Actor)
EndEvent
