scoreboard players set #kgvl kgvl.flow_O 0
scoreboard players set #kgvl kgvl.flow_P 0
function flow_main:j
scoreboard players add #kgvl kgvl.flow_P 1000
function flow_main:l
scoreboard players operation #kgvl kgvl.flow_Q = #kgvl kgvl.flow_P
scoreboard players operation #kgvl kgvl.flow_Q *= #kgvl kgvl.flow_R
return run scoreboard players operation #kgvl kgvl.flow_Q += #kgvl kgvl.flow_O
