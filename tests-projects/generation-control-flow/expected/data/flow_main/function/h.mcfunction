scoreboard players set #kgvl kgvl.flow_Y 0
scoreboard players set #kgvl kgvl.flow_Z 0
function flow_main:i
scoreboard players add #kgvl kgvl.flow_Z 1000
function flow_main:k
scoreboard players operation #kgvl kgvl.flow_10 = #kgvl kgvl.flow_Z
scoreboard players operation #kgvl kgvl.flow_10 *= #kgvl kgvl.flow_11
return run scoreboard players operation #kgvl kgvl.flow_10 += #kgvl kgvl.flow_Y
