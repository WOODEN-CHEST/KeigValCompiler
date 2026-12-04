scoreboard players set #kgvl kgvl.flow_1a -1
scoreboard players set #kgvl kgvl.flow_1b 0
execute if function flow_main:z run return run scoreboard players get #kgvl kgvl.flow_1c
return run scoreboard players get #kgvl kgvl.flow_1a
