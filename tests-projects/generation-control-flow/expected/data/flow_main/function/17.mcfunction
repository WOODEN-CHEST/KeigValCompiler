execute unless score #kgvl kgvl.flow_1j matches ..5 run return 0
execute if score #kgvl kgvl.flow_1j > #kgvl kgvl.flow_1g run return 0
scoreboard players operation #kgvl kgvl.flow_1i = #kgvl kgvl.flow_1g
scoreboard players operation #kgvl kgvl.flow_1i += #kgvl kgvl.flow_1j
execute if score #kgvl kgvl.flow_1i = #kgvl kgvl.flow_g run return run function flow_main:18
scoreboard players add #kgvl kgvl.flow_1f 1
scoreboard players set #kgvl kgvl.flow_1i 14
scoreboard players operation #kgvl kgvl.flow_1i += #kgvl kgvl.flow_g
execute if score #kgvl kgvl.flow_1f > #kgvl kgvl.flow_1i run return run function flow_main:19
scoreboard players add #kgvl kgvl.flow_1j 1
return run function flow_main:17
