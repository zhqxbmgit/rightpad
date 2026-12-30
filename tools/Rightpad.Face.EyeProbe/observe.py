# Compiled into the diagnostic copy of the existing CPU locator. Six
# additional landmarks per eye from the very same reply, never a second
# detector. Off-image marks are unavailable, never a substitute position.
def diagnostic_positions(faces):
    if len(faces) == 1 and len(faces[0]) == 478:
        marks = positions(faces[0], (385, 380, 386, 374, 387, 373,
                                     160, 144, 159, 145, 158, 153))
        if marks:
            return struct.pack("<24d", *marks)
    return bytes(192)
