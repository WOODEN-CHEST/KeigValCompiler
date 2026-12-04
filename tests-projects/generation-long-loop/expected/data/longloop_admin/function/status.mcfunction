execute if data storage longloop:main {Stopped:"b3e5578d63199367"} run tellraw @s ["","longloop: stopped by ",{storage:"longloop:main",nbt:"StoppedBy",interpret:true},", build ","b3e5578d63199367"]
execute if data storage longloop:main {Stopped:"b3e5578d63199367"} run return 2
tellraw @s ["","longloop: ended, build ","b3e5578d63199367"]
return 0
