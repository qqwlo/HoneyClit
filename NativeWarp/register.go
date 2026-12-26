package main

import (
	"crypto/rand"
	"encoding/binary"
	"encoding/hex"
)

// RFC 8489 binding request with a fresh transaction ID and RFC 5780 padding.
// AWG sends this optional I1 on its own socket, never to a separate STUN service.
func bindingRequest() (string, error) {
	packet := make([]byte, 192)
	binary.BigEndian.PutUint16(packet, 1)
	binary.BigEndian.PutUint16(packet[2:], uint16(len(packet)-20))
	binary.BigEndian.PutUint32(packet[4:], 0x2112a442)
	if _, err := rand.Read(packet[8:20]); err != nil {
		return "", err
	}
	binary.BigEndian.PutUint16(packet[20:], 0x0026)
	binary.BigEndian.PutUint16(packet[22:], uint16(len(packet)-24))
	if _, err := rand.Read(packet[24:]); err != nil {
		return "", err
	}
	return "<b 0x" + hex.EncodeToString(packet) + ">", nil
}
