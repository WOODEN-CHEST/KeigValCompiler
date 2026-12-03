function longloop_main:8
data modify storage longloop:main Stopped set value "16aeebac2fbbbe6b"
data modify storage longloop:main StoppedBy set value "stop"
say longloop: stopped. It stays stopped until "function longloop_admin:resume" runs.
