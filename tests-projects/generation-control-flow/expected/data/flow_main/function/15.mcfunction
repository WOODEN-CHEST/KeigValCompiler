execute unless score #kgvl kgvl.flow_1g matches ..5 run return 0
scoreboard players operation #kgvl kgvl.flow_1i = #kgvl kgvl.flow_g
scoreboard players remove #kgvl kgvl.flow_1i 3
execute if score #kgvl kgvl.flow_1g = #kgvl kgvl.flow_1i run return run function flow_main:16
scoreboard players set #kgvl kgvl.flow_1j 0
execute if function flow_main:17 run return 1
execute if score #kgvl kgvl.flow_1g = #kgvl kgvl.flow_g run return 0
scoreboard players add #kgvl kgvl.flow_1g 1
return run function flow_main:15
