package main

import (
	"bytes"
	"context"
	"crypto/ecdh"
	"crypto/rand"
	"encoding/base64"
	"encoding/binary"
	"encoding/hex"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"net/http"
	"net/netip"
	"regexp"
	"time"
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

const api = "https://api.cloudflareclient.com/v0i1909051800/reg"

var registrationError = errors.New("registration")
var rateError = errors.New("limit")

type result struct {
	ID     string
	Token  string
	Config struct {
		Interface struct{ Addresses struct{ V4, V6 string } }
		Peers     []struct {
			Key string `json:"public_key"`
		}
	}
}

func request(ctx context.Context, client *http.Client, method, url, token string, body any) (result, error) {
	var response struct {
		Result  result
		Success *bool
	}
	var data io.Reader
	if body != nil {
		b, _ := json.Marshal(body)
		data = bytes.NewReader(b)
	}
	req, err := http.NewRequestWithContext(ctx, method, url, data)
	if err != nil {
		return result{}, registrationError
	}
	req.Header.Set("Content-Type", "application/json")
	req.Header.Set("User-Agent", "HoneyClit/1.0 Windows")
	if token != "" {
		req.Header.Set("Authorization", "Bearer "+token)
	}
	res, err := client.Do(req)
	if err != nil {
		return result{}, registrationError
	}
	defer res.Body.Close()
	if res.StatusCode == 429 {
		return result{}, rateError
	}
	if res.StatusCode/100 != 2 {
		return result{}, registrationError
	}
	if res.StatusCode == 204 && method == "PATCH" {
		return result{}, nil
	}
	if json.NewDecoder(io.LimitReader(res.Body, 128<<10)).Decode(&response) != nil || response.Success != nil && !*response.Success {
		return result{}, registrationError
	}
	return response.Result, nil
}

// Only the public key is sent to Cloudflare. No automatic registration on retries.
func register(ctx context.Context, client *http.Client, version string, ipv6 bool) (string, error) {
	if version != "2.0" && version != "3.0" && version != "3.1" {
		return "", invalid
	}
	key, err := ecdh.X25519().GenerateKey(rand.Reader)
	if err != nil {
		return "", registrationError
	}
	pub := base64.StdEncoding.EncodeToString(key.PublicKey().Bytes())
	r, err := request(ctx, client, "POST", api, "", map[string]string{
		"key": pub, "type": "Windows", "locale": "en_US", "install_id": "", "fcm_token": "",
		"tos": time.Now().UTC().Format("2006-01-02T15:04:05.000Z"), "tunnel_type": "wireguard", "key_type": "curve25519"})
	if err != nil {
		return "", err
	}
	if !regexp.MustCompile("^[A-Za-z0-9_-]{1,128}$").MatchString(r.ID) || r.Token == "" {
		return "", registrationError
	}
	url := api + "/" + r.ID
	updated, err := request(ctx, client, "PATCH", url, r.Token, map[string]bool{"warp_enabled": true})
	if err != nil {
		return "", err
	}
	if len(updated.Config.Peers) == 0 || updated.Config.Interface.Addresses.V4 == "" {
		updated, err = request(ctx, client, "GET", url, r.Token, nil)
		if err != nil {
			return "", err
		}
	}
	c := updated.Config
	if len(c.Peers) != 1 || !validKey(c.Peers[0].Key) {
		return "", registrationError
	}
	v4, err := netip.ParseAddr(c.Interface.Addresses.V4)
	if err != nil || !v4.Is4() {
		return "", registrationError
	}
	address := v4.String() + "/32"
	routes := "0.0.0.0/0"
	if ipv6 {
		v6, err := netip.ParseAddr(c.Interface.Addresses.V6)
		if err != nil || !v6.Is6() || v6.Zone() != "" {
			return "", errors.New("ipv6")
		}
		address += ", " + v6.String() + "/128"
		routes += ", ::/0"
	}
	// The remote peer is plain WireGuard. Only use client-side options.
	options := "Jc = 19\nJmin = 584\nJmax = 983\n"
	keep := "25"
	if version != "2.0" {
		keep = "25-35"
		options += "RekeyAfterTime = 100-120\nRekeyTimeout = 3-7\nRejectAfterTime = 150-180\nKeepaliveTimeout = 5-15\nMaxHandshakeAttempts = 15-20\n"
	}
	if version != "2.0" {
		options += "ContentPaddingAddition = 10-100\n"
	}
	return fmt.Sprintf("[Interface]\nPrivateKey = %s\nAddress = %s\nDNS = 1.1.1.1, 1.0.0.1\nMTU = 1280\n%s\n[Peer]\nPublicKey = %s\nEndpoint = engage.cloudflareclient.com:4500\nAllowedIPs = %s\nPersistentKeepalive = %s\n",
		base64.StdEncoding.EncodeToString(key.Bytes()), address, options, c.Peers[0].Key, routes, keep), nil
}
