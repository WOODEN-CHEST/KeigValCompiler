scoreboard players set #kgvl kgvl.calls_V 0
execute if score #kgvl kgvl.calls_P matches 1 if score #kgvl kgvl.calls_Q matches 1 run scoreboard players set #kgvl kgvl.calls_V 1
return run scoreboard players get #kgvl kgvl.calls_V
