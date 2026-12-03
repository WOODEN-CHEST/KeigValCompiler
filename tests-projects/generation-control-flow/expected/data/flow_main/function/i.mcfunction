scoreboard players add #kgvl kgvl.flow_Q 1
execute if score #kgvl kgvl.flow_Q matches 3 run return run function flow_main:j
execute if score #kgvl kgvl.flow_Q > #kgvl kgvl.flow_7 run return 0
scoreboard players operation #kgvl kgvl.flow_R += #kgvl kgvl.flow_Q
execute if score #kgvl kgvl.flow_Q matches ..11 run function flow_main:i
