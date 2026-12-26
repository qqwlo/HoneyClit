package main

import (
	"bytes"
	"compress/zlib"
	"encoding/base64"
	"encoding/binary"
	"encoding/json"
	"errors"
	"io"
	"net/netip"
	"strings"
	"unicode/utf8"
)

var unsupportedKey = errors.New("unsupportedKey")

// AmneziaVPN user exports contain a Qt qCompress block or plain JSON.
// Only retain the selected client tunnel, never the outer server credentials.
func clientConfig(input string) (string, error) {
	input = strings.TrimSpace(strings.TrimPrefix(input, "\ufeff"))
	b := []byte(input)
	if strings.HasPrefix(input, "vpn://") {
		s := strings.TrimRight(strings.TrimSpace(input[6:]), "=")
		var err error
		b, err = base64.RawURLEncoding.Strict().DecodeString(s)
		if err != nil {
			return "", invalid
		}
		if len(b) > 6 && b[0] == 0 {
			size := int(binary.BigEndian.Uint32(b))
			if size < 2 || size > 1<<20 {
				return "", invalid
			}
			zr, err := zlib.NewReader(bytes.NewReader(b[4:]))
			if err != nil {
				return "", invalid
			}
			defer zr.Close()
			b, err = io.ReadAll(io.LimitReader(zr, int64(size+1)))
			if err != nil || len(b) != size {
				return "", invalid
			}
		}
	} else if strings.HasPrefix(input, "[") {
		if len(input) > 65536 {
			return "", invalid
		}
		return input, nil
	}
	if !utf8.Valid(b) {
		return "", invalid
	}
	var root struct {
		Containers                                       []map[string]json.RawMessage
		DefaultContainer, Dns1, Dns2, Password, UserName string
	}
	if json.Unmarshal(b, &root) != nil {
		return "", invalid
	}
	if root.Password != "" || root.UserName != "" || len(root.Containers) > 32 {
		return "", unsupportedKey
	}
	for _, container := range root.Containers {
		var name string
		if json.Unmarshal(container["container"], &name) != nil {
			continue
		}
		if root.DefaultContainer != "" && name != root.DefaultContainer {
			continue
		}
		for _, proto := range []string{"awg", "wireguard", "wg"} {
			var fields map[string]json.RawMessage
			if json.Unmarshal(container[proto], &fields) != nil {
				continue
			}
			raw := fields["last_config"]
			if raw == nil {
				raw = fields["lastConfig"]
			}
			var text string
			if json.Unmarshal(raw, &text) == nil {
				raw = []byte(text)
			}
			var client struct{ Config string }
			if json.Unmarshal(raw, &client) != nil || client.Config == "" {
				continue
			}
			config := client.Config
			for i, dns := range []string{root.Dns1, root.Dns2} {
				token := []string{"$PRIMARY_DNS", "$SECONDARY_DNS"}[i]
				if strings.Contains(config, token) {
					if _, err := netip.ParseAddr(dns); err != nil {
						return "", invalid
					}
					config = strings.ReplaceAll(config, token, dns)
				}
			}
			if len(config) > 65536 {
				return "", invalid
			}
			return config, nil
		}
	}
	return "", unsupportedKey
}
