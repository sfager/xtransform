<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="xml" omit-xml-declaration="yes"/>
<xsl:template match="doc"><out>   <xsl:text>  kept  </xsl:text>   <xsl:value-of select="'v'"/>
  <xsl:apply-templates/>   </out></xsl:template>
<xsl:template match="b"><xsl:text> [</xsl:text><xsl:value-of select="."/><xsl:text>] </xsl:text></xsl:template>
</xsl:stylesheet>
