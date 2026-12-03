scoreboard players add #kgvl kgvl.flow_O 1
execute if score #kgvl kgvl.flow_O matches 3 run return run function flow_main:k
execute if score #kgvl kgvl.flow_O > #kgvl kgvl.flow_7 run return 0
scoreboard players operation #kgvl kgvl.flow_P += #kgvl kgvl.flow_O
execute if score #kgvl kgvl.flow_O matches ..11 run function flow_main:j
