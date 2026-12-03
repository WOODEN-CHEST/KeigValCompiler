execute if data storage messages:main {Stopped:"452c8d14c460bf93"} run tellraw @s ["","messages: stopped by ",{storage:"messages:main",nbt:"StoppedBy",interpret:true},", build ","452c8d14c460bf93"]
execute if data storage messages:main {Stopped:"452c8d14c460bf93"} run return 2
tellraw @s ["","messages: ended, build ","452c8d14c460bf93"]
return 0
