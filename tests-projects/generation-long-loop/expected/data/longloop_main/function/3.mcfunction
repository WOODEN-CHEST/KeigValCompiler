execute if data storage longloop:main {Stopped:"a7cf5dd7b2f6b580"} run return 0
scoreboard objectives remove kgvl.longloop_1
scoreboard objectives add kgvl.longloop_1 dummy
scoreboard objectives remove kgvl.longloop_2
scoreboard objectives add kgvl.longloop_2 dummy
function longloop_main:1
scoreboard players set #kgvl kgvl.longloop_0 1
