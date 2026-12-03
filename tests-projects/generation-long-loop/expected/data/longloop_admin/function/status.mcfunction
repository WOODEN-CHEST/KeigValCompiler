execute if data storage longloop:main {Stopped:"16aeebac2fbbbe6b"} run tellraw @s ["","longloop: stopped by ",{storage:"longloop:main",nbt:"StoppedBy",interpret:true},", build ","16aeebac2fbbbe6b"]
execute if data storage longloop:main {Stopped:"16aeebac2fbbbe6b"} run return 2
tellraw @s ["","longloop: ended, build ","16aeebac2fbbbe6b"]
return 0
