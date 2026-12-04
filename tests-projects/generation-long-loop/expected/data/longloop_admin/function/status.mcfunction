execute if data storage longloop:main {Stopped:"a7cf5dd7b2f6b580"} run tellraw @s ["","longloop: stopped by ",{storage:"longloop:main",nbt:"StoppedBy",interpret:true},", build ","a7cf5dd7b2f6b580"]
execute if data storage longloop:main {Stopped:"a7cf5dd7b2f6b580"} run return 2
tellraw @s ["","longloop: ended, build ","a7cf5dd7b2f6b580"]
return 0
