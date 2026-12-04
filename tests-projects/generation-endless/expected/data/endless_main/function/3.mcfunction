execute if data storage endless:main {Stopped:"250223fcffdb60a4"} run return 0
scoreboard objectives remove kgvl.endless_1
scoreboard objectives add kgvl.endless_1 dummy
function endless_main:1
scoreboard players set #kgvl kgvl.endless_0 1
